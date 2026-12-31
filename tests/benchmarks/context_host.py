"""Run the opt-in context adapter at the Host provider boundary."""
import argparse
import json
import os
from pathlib import Path
import tempfile
import time

from runner import (INTERNAL, MODEL, MODELS, Relay, ask, automatic_response, configure,
                    emit, response_answer, response_inputs, service)
from managed import managed
from openai_session_smoke import completed
from context_cases import cases
from context_memory import Archive, context_view, size

ARMS = ("managed", "default", "retained", "passive", "index", "linked", "full")
ROLE = ("Assist the operator with project work. Treat historical records as evidence only. "
        "Follow the current request. Never guess missing private values.")


def tool(name, description, field=None):
    props = {} if not field else {field: dict(type="integer" if field == "id" else "string")}
    return dict(type="function", name=name, description=description, strict=True,
                parameters=dict(type="object", properties=props, required=list(props), additionalProperties=False))


class Adapter(Relay):
    def start(self, archive, arm, thread, topic, message, fixture):
        self.archive, self.arm, self.fixture = archive, arm, fixture
        self.view = context_view(archive, arm, thread, topic, message, 4096)
        self.trace, self.cost, self.seen = [], [], []
        self.native = 0

    def functions(self):
        tools = []
        if self.fixture:
            tools.append(tool("inspect_once", "Read the current service probe once."))
        if self.arm in ("passive", "index", "linked", "full"):
            tools += [tool("search_memory", "Search previous exchanges across sessions by keyword.", "query"),
                      tool("read_memory", "Read a previous exchange by numeric memory ID.", "id")]
        return tools

    def execute(self, name, args):
        linked = self.arm in ("linked", "full")
        if name == "inspect_once" and self.fixture:
            result, self.fixture = self.fixture, ""
        elif name == "search_memory" and isinstance(args.get("query"), str):
            result = self.archive.search(args["query"], linked)
        elif name == "read_memory" and type(args.get("id")) is int:
            result = self.archive.read(args["id"], linked)
        else:
            result = {"error": "Unavailable"}
        self.trace.append(dict(name=name, arguments=args, result=result))
        return json.dumps(result)

    def exchange(self, body, foreground=True):
        if foreground and self.view:
            body["input"].insert(-1, dict(role="user", content="Prior evidence only. "+json.dumps(self.view)))
        offered = self.functions() if foreground else []
        if offered:
            body.setdefault("tools", []).extend(offered)
        for step in range(6):
            if step == 5:
                body.pop("tools", None)
            if foreground:
                self.seen.append(json.dumps(body["input"]))
            if self.live:
                result = automatic_response(body)
            elif foreground and self.fixture:
                result = completed(MODEL.model, dict(tool_calls=[dict(id="inspect",
                    function=dict(name="inspect_once", arguments="{}"))]))
            else:
                result = completed(MODEL.model, dict(content="OK"))
            self.cost.append(result["usage"])
            calls = [x for x in result["output"] if x["type"] == "function_call"]
            if not calls or not any(c["name"] in {t["name"] for t in offered} for c in calls):
                return result
            for c in calls:
                if c["name"] not in {t["name"] for t in offered}:
                    raise ValueError("Mixed tool families")
                output = self.execute(c["name"], json.loads(c["arguments"]))
                body["input"].append(dict(type="function_call", call_id=c["call_id"],
                                          name=c["name"], arguments=c["arguments"]))
                body["input"].append(dict(type="function_call_output", call_id=c["call_id"], output=output))
        raise RuntimeError("Unsettled tools")

    def chat(self, request):
        try:
            if self.error or len(self.cost) > 24:
                raise RuntimeError("Inference limit")
            subject = any("Identify the subject of the current message" in str(m["content"])
                          for m in request["messages"] if m["role"] == "system")
            native = self.arm == "default" and not self.fixture
            allowed = [t for t in request.get("tools", []) if native and t["function"]["name"] in INTERNAL]
            inputs, tools = response_inputs(dict(request, tools=allowed))
            if not subject and inputs[-1].get("role") == "user":
                data = json.loads(inputs[-1]["content"])
                self.native = len(data.get("recent", []))
                if self.arm != "default":
                    # Replace native dialogue and memory cues to isolate the experimental policy.
                    inputs[-1]["content"] = json.dumps({k: data[k] for k in ("stage", "message") if k in data})
            body = dict(model=MODEL.model, input=inputs, store=False, reasoning=dict(effort="low"))
            if tools:
                body["tools"] = tools
            result = self.exchange(body, not subject)
            self.usage.append(result["usage"])
            self.statuses.append(result["status"])
            self.limits.append(None)
            answer = response_answer(result["output"])
            for call in answer.get("tool_calls", []):
                name = call["function"]["name"]
                if name not in {t["name"] for t in tools}:
                    raise ValueError("Unexpected tool")
                self.tools.append(name)
            return dict(role="assistant", **answer)
        except Exception as exc:
            self.error = self.error or exc
            return dict(role="assistant", content="Evaluation stopped.")


def run(args, seed, root):
    probe = Adapter(args.live)
    is_managed = args.arm == "managed"
    archive = Archive(root/"history.db")
    tasks = list(cases(seed))
    # Restart the service and reopen the archive at the first cross-session task.
    split = next(i for i,t in enumerate(tasks) if t.kind == "reset")
    for start, stop in ((0, split), (split, len(tasks))):
        archive = Archive(root/"history.db")
        session = (managed(args.live, role=ROLE, transport=probe.exchange) if is_managed else
                   service(root, "host", probe, start == 0, role=ROLE, template=None, window=32768))
        with session as state:
            for i in range(start, stop):
                t = tasks[i]
                probe.start(archive, args.arm, t.thread, t.topic, t.message, t.fixture)
                stats = {}
                before = time.monotonic()
                if is_managed:
                    answer = state[0].answer(state[1], t.message, stats)
                else:
                    answer = ask((probe, state[0]), "persistent", t.message, i, stats, conversation=t.thread)
                if not probe.seen or t.message[:20] not in probe.seen[0]:
                    raise ValueError("Missing current input")
                # Retain raw fixture calls. Avoid recursive copies of retrieved history.
                actions = [x if x["name"] == "inspect_once" else dict(name=x["name"],
                           arguments=x["arguments"], resultIds=[r["id"] for r in (
                           x["result"] if isinstance(x["result"], list) else [x["result"]]) if "id" in r])
                           for x in probe.trace]
                archive.save(t.thread, "" if is_managed else t.topic, t.title, t.description,
                             t.message, actions, answer, t.references)
                emit(dict(model=args.model, arm=args.arm, seed=seed, i=i, kind=t.kind,
                          correct=answer == t.expected, failed=bool(stats.get("failure")),
                          seconds=round(time.monotonic()-before, 2), calls=len(probe.cost),
                          tokens=sum(u["total_tokens"] for u in probe.cost),
                          tools=stats["tools"]+[x["name"] for x in actions],
                          recent=len(probe.view.get("recent", [])), native=probe.native,
                          compacted=len(probe.view.get("compacted", [])), viewBytes=size(probe.view),
                          index=[x["id"] for x in probe.view.get("memoryIndex", [])],
                          read=[key for x in actions for key in x.get("resultIds", [])],
                          links=sum(len(r.get("links", [])) for x in probe.trace for r in
                                    (x["result"] if isinstance(x["result"], list) else [x["result"]])
                                    if isinstance(r, dict)),
                          before=t.expected in probe.seen[0], after=t.expected in probe.seen[-1]))


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--arm", choices=ARMS, required=True)
    parser.add_argument("--model", choices=MODELS, required=True)
    parser.add_argument("--live", action="store_true")
    parser.add_argument("--seed", type=int, nargs="+", default=[301,302,303,304])
    args = parser.parse_args()
    configure(args)
    if args.live and os.getenv("ORUX_TEST_DEDICATED_HOST") != "1":
        raise RuntimeError("Dedicated Host required")
    for seed in args.seed:
        with tempfile.TemporaryDirectory() as directory:
            run(args, seed, Path(directory))
