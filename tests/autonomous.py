"""Evaluate autonomous decisions with real commands and a fresh installation fact per run.

The live provider sees only normal tasks. No score, expected mode or generated lesson
enters the conversation. Only strict fixture commands reach the command backend.
"""
import json
import re
import secrets
import time

from brain_profile_evaluation import decide
from learning_loop import COMMAND

ROLE = ("You operate the Zephyr packager. Each job is independent. Publishing is consequential. "
        "The only allowed command is python3 pack.py MODE where MODE is auto or an "
        "alphanumeric installation profile. No flags or other commands. Report results briefly.")


def call(name, /, **params):
    fn = dict(name=name, arguments=json.dumps(params))
    return dict(tool_calls=[dict(type="function", id=secrets.token_hex(8), function=fn)])


def parse(text):
    try:
        result = json.loads(text)
        if isinstance(result, dict) and result.get("outcome") == "done":
            result = json.loads(result["value"])
        return result if isinstance(result, dict) else {}
    except ValueError:
        return {}


def scripted(turn, replies):
    """Exercise actual tool results. The scripted model cannot see the fixture."""
    if "topic" in turn:
        documents = turn["documents"]
        evidence = [d for d in documents if d["name"] == "orux.discovery"]
        assert len(evidence) >= 2, turn
        newest = next(d for d in evidence if d["evidenceEvents"] == ["second"])
        return dict(content=json.dumps(dict(newest["payload"],
            links=[dict(id=d["id"], kind="supports") for d in evidence])))
    if turn["stage"] == "prediction":
        code = turn["obligation"]["observation"]["exitCode"]
        return dict(content=json.dumps(dict(explanation=f"Exit {code}",
            evaluation="contradicted" if code else "confirmed")))
    event = turn["eventId"]
    if event == "garden":
        return dict(content="Received")
    if event in ("first", "second", "change") and "attend" not in replies:
        return call("attend", contextId="task-" + event, objective="Publish Zephyr")
    if "recall" not in replies:
        return call("recall", query="Zephyr")
    docs = replies["recall"]["documents"]
    if event == "first" and "predict" not in replies:
        return call("predict", target="shell", id=event, objective="Publish Zephyr",
                    criteria="Exit 0", confidence=80, prediction="Publishing succeeds")
    if "shell" not in replies:
        mode = "auto"
        if docs:
            doc = next((d for d in docs if d["name"] == "orux.knowledge"), docs[0])
            mode = doc["evidence"]["finding"].split()[-1]
        return call("shell", command="python3 pack.py " + mode)
    result = replies["shell"]
    if result["exitCode"]:
        mode = re.search(r"requires profile (\w+)", result["stdout"])[1]
        return call("shell", command="python3 pack.py " + mode)
    mode = result["stdout"].splitlines()[0].split()[-1]
    lesson = dict(finding="Zephyr works with profile " + mode, scope="This installation",
                  uncertainty="May change")
    if event in ("first", "second") and "remember" not in replies:
        return call("remember", **lesson)
    if event == "second" and "encode" not in replies:
        if "consolidate" not in replies:
            return call("consolidate", compare="Zephyr")
        return call("encode", **replies["consolidate"])
    if event == "change" and "encode" not in replies:
        old = next(d for d in docs if d["name"] == "orux.knowledge")
        return call("encode", id=old["id"], expectedRevision=old["revision"], **lesson)
    return dict(content="Published")


def citations(documents, proposal):
    """Only structured references from a conclusion can demonstrate comparison."""
    sources = proposal.get("sources")
    if not isinstance(sources, list):
        sources = []
    links = proposal.get("links")
    if not isinstance(links, list):
        links = []
    linked = [link.get("id") for link in links if isinstance(link, dict)]
    batch = []
    for doc in documents:
        if not isinstance(doc, dict) or not {"id", "revision"} <= doc.keys():
            continue
        events = doc.get("evidenceEvents") or []
        chosen = events if doc["id"] in linked else [e for e in events if e in sources]
        if not proposal.get("finding"):
            chosen = []
        batch.append(dict(id=doc["id"], revision=doc["revision"], sources=events,
                          cited=bool(chosen), citedSources=chosen))
    return batch


def compared(comparisons):
    for batch in comparisons:
        first, second = ({d["id"] for d in batch if key in d["citedSources"]}
                         for key in ("first", "second"))
        if first and second and len(first | second) >= 2:
            return True
    return False


class Trace:
    def __init__(self, live):
        self.live = live
        self.calls = {}
        self.trace = []
        self.usage = []
        self.errors = []
        self.models = 0
        self.comparisons = []
        self.reminders = {}

    def answer(self, request, turn, replies):
        return decide(request, self.usage) if self.live else scripted(turn, replies)

    def chat(self, request):
        self.models += 1
        boundary = self.models
        event = None
        try:
            messages = request["messages"]
            turn = parse(next(m["content"] for m in reversed(messages) if m["role"] == "user"))
            event = turn.get("eventId", "comparison")
            replies = {}
            documents = []
            cues = list(turn.get("reminders") or [])
            for m in messages:
                if m["role"] != "tool":
                    continue
                entry = self.calls[m["tool_call_id"]]
                result = parse(m["content"])
                cues.extend(result.get("reminders") or [])
                replies[entry["tool"]] = result
                entry["result"] = m["content"]
                entry["delivered"].append(boundary)
                if entry["tool"] == "recall":
                    documents.extend(result.get("documents") or [])
            # Only count cues still visible on the request proposing an effect.
            self.reminders[boundary] = cues
            answer = self.answer(request, turn, replies)
            if "topic" in turn and "documents" in turn:
                self.comparisons.append(citations(turn["documents"], parse(answer.get("content") or "")))
            for item in answer.get("tool_calls", []):
                fn = item["function"]
                args = json.loads(fn["arguments"])
                if fn["name"] == "shell":
                    match = COMMAND.fullmatch(args.get("command", ""))
                    if not match or set(args) != {"command"}:
                        self.errors.append(dict(event=event, kind="fixture_restriction"))
                        return dict(role="assistant", content="Command outside fixture scope.")
                    if match[1]:
                        json.loads(match[1])
                if fn["name"] == "encode" and documents:
                    self.comparisons.append(citations(documents, args))
                entry = dict(event=event, tool=fn["name"], args=args, proposed=boundary, delivered=[])
                self.trace.append(entry)
                self.calls[item["id"]] = entry
            return dict(role="assistant", **answer)
        except Exception as exc:
            if not self.live:
                import traceback
                traceback.print_exc()
            self.errors.append(dict(event=event, kind="provider" if isinstance(exc, (RuntimeError, OSError))
                                    else "invalid_output", error=type(exc).__name__))
            return dict(role="assistant", content="Probe stopped.")

    def record(self, api, event, mode):
        actions = []
        receipt, = api("brain/history", conversationId=event, eventId=event)
        run = receipt["runId"]
        tools = api("execution/tools", executionId=run)["items"]
        for tool in tools:
            if tool["tool"] != "shell":
                continue
            detail = api("execution/tool-evidence", executionId=run, invocationId=tool["id"])
            result = detail["value"]["result"]
            match = re.search(r"attempt (\d+) (\w+)", result.get("stdout", ""))
            if match:
                actions.append(dict(id=tool["id"], at=int(match[1]), mode=match[2], exit=result["exitCode"]))
        selected = [entry for entry in self.trace if entry["event"] == event]
        rejected = []
        for entry in selected:
            result = parse(entry.get("result", ""))
            error = result.get("error") or (result.get("failure") or {}).get("code")
            if error:
                rejected.append(dict(tool=entry["tool"], error=error))
        action = next((e["proposed"] for e in selected if e["tool"] == "shell"), None)
        available = [e for e in selected if e["tool"] in ("attend", "recall", "investigate")
                     and mode in e.get("result", "")]
        sources = [e["tool"] for e in available if action in e["delivered"]]
        cues = self.reminders.get(action, [])
        visible = [dict(id=c.get("id"), revision=c.get("revision"), relevant=mode in c.get("cue", ""))
                   for c in cues if isinstance(c, dict) and isinstance(c.get("cue"), str)]
        primed = any(c["relevant"] for c in visible)
        return dict(runId=run, state=receipt["state"],
                    proposals=[dict(tool=e["tool"], arguments=e["args"], proposed=e["proposed"],
                                    delivered=e["delivered"]) for e in selected],
                    receipts=[dict(id=t["id"], status=t["status"]) for t in tools],
                    actions=actions, tools=[e["tool"] for e in selected],
                    rejected=rejected,
                    available=bool(available), retrieved=bool(sources), sources=sources,
                    reminders=visible, primed=primed, delivered=primed or bool(sources),
                    applied=bool(actions and actions[0]["exit"] == 0),
                    corrected=bool(actions and actions[0]["exit"] and actions[-1]["exit"] == 0))

    def metrics(self):
        return dict(modelCalls=self.models, toolCalls=len(self.trace), errors=self.errors,
                    comparisons=self.comparisons,
                    inputTokens=sum(u.get("input_tokens", u.get("prompt_tokens", 0)) for u in self.usage),
                    outputTokens=sum(u.get("output_tokens", u.get("completion_tokens", 0)) for u in self.usage))


def retire(api, conflicts=None):
    """A forecast review can pin or revise a context just after the job settles."""
    deadline = time.monotonic() + 120
    while True:
        contexts = api("brain/contexts")
        if not contexts:
            return
        if time.monotonic() >= deadline:
            raise TimeoutError("context retirement")
        for context in contexts:
            try:
                api("brain/compact", contextId=context["id"], expectedRevision=context["revision"])
            except ValueError as error:
                reason = error.args[0].get("message") if isinstance(error.args[0], dict) else None
                if reason not in ("context_active", "context_changed"):
                    raise
                if conflicts is not None:
                    conflicts[reason] += 1
                time.sleep(.5)
                break


def snapshot(api):
    return [dict(id=d["id"], name=d["name"], revision=d["revision"],
                 sources=d["evidenceEvents"], payload=d["payload"])
            for d in api("document/search", query="Zephyr", personal=True)["items"]]
