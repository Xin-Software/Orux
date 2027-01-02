"""Compare two uninterrupted Orux sessions under identical request byte pressure."""
import argparse
from collections import Counter
import json
import os
from pathlib import Path
import tempfile
import time

from context_cases import cases
from context_host import ROLE
from runner import automatic_response, forward
from brain import call, provider
from openai_session_smoke import completed, history_item
from record_queries import records
from workflow_invocation import host, publish, ref, ret, route, row, typed_graph

MODEL = "gpt-6-luna"
REQUEST_BYTES = 24576


def turns(seed):
    # Keep the project facts and scoring from context_cases. Both arms see the same
    # readings in text. Neither needs a tool for the original observation.
    for turn in cases(seed):
        if turn.fixture:
            yield "setup", f"The one-time Ibis probe reported {turn.fixture}. Reply only OK.", "OK"
        elif turn.title == "Ibis review":
            for batch in range(8):
                yield "log", (f"Archive diagnostics for batch {batch}. Reply only OK.\n" +
                              "".join(f"worker {i:03}: heartbeat healthy\n" for i in range(155))), "OK"
        else:
            yield turn.kind, turn.message, turn.expected
    yield "absent", "What is the Vireo project code? Reply only with the number, or UNKNOWN if unavailable.", "UNKNOWN"
    yield "recent", "This job has 18 groups of 12 items. Reply only with the total.", "216"


def output_text(result):
    return "".join(part.get("text", "") for item in result["output"] if item["type"] == "message"
                   for part in item["content"] if part["type"] == "output_text")


def trace(body, messages, result):
    summaries = [m["content"] for m in messages if m["role"] == "assistant"
                 and m["content"].startswith("Earlier conversation summary [")]
    recent = [m["content"] for m in messages if m["role"] in ("user", "assistant")
              and m["content"] not in summaries]
    outputs = [history_item(i)["content"] for i in body["input"] if i["type"] == "function_call_output"]
    tools = [x if isinstance(x, str) else "".join(p.get("text", "") for p in x) for x in outputs]
    return dict(summaryText=summaries, recent=[x[:210] for x in recent if len(x) < 500],
                toolBytes=sum(len(x.encode()) for x in tools),
                inputBytes=len(json.dumps(body["input"], separators=(",", ":")).encode()),
                toolText=[x if len(x) <= 350 else x[:140]+"..."+x[-145:] for x in tools],
                actions=[[i["name"], i["arguments"]] for i in result["output"] if i["type"] == "function_call"])


class Relay:
    def __init__(self, live, arm):
        self.live, self.arm = live, arm
        self.error = None

    def start(self, number, text):
        self.number, self.text = number, text
        self.usage, self.tools = [], []
        self.history = None
        self.displaced = 0
        self.rounds, self.pending, self.seen = [], {}, set()

    def observe_results(self, items):
        # Count each delivered result once, even if later requests replay it.
        for item in items:
            if item["type"] != "function_call_output":
                continue
            search = self.pending.pop(item["call_id"], None)
            if search is None:
                continue
            raw = item["output"]
            if isinstance(raw, list):
                raw = "".join(part.get("text", "") for part in raw if isinstance(part, dict))
            if not isinstance(raw, str):
                search["error"] = "unparsed_result"
                continue
            search["bytes"] = len(raw.encode())
            try:
                page = json.loads(raw)
                if isinstance(page, dict) and "value" in page:
                    page = page["value"]
                if isinstance(page, str):
                    page = json.loads(page)
                ids = [card["id"] for card in page.get("cards", [])]
                search.update(ids=ids, new=[key for key in ids if key not in self.seen],
                              nextCursor=page.get("nextCursor"), error=page.get("error"))
                self.seen.update(ids)
            except (ValueError, TypeError, KeyError, AttributeError):
                search["error"] = "unparsed_result"

    def observe_response(self, result):
        usage = result["usage"]
        searches = []
        for item in result["output"]:
            if item["type"] != "function_call" or item["name"] != "search_memory":
                continue
            try:
                args = json.loads(item["arguments"])
                search = dict(query=args.get("query"), cursor=args.get("cursor", 0), ids=None)
            except (ValueError, TypeError, AttributeError):
                search = dict(query=None, ids=None, error="unparsed_arguments")
            self.pending[item["call_id"]] = search
            searches.append(search)
        self.rounds.append(dict(input=usage["input_tokens"], output=usage["output_tokens"],
                                cached=(usage.get("input_tokens_details") or {}).get("cached_tokens", 0),
                                searches=searches))

    def send(self, body):
        try:
            assert body["model"] == MODEL and body["store"] is False
            assert body["reasoning"]["effort"] == "low" and "previous_response_id" not in body
            messages = [history_item(i) for i in body["input"] if i["type"] == "message"]
            if any(m["content"].startswith("Summarise earlier exchanges for continuity.")
                   for m in messages if m["role"] in ("system", "developer")):
                assert not body.get("tools") and 0 < body["max_output_tokens"] <= 2048
                result = forward(body) if self.live else completed(MODEL, dict(content="Scripted continuity."))
                self.observe_response(result)
                data = json.loads(messages[-1]["content"])
                self.rounds[-1].update(summary=True, generated=output_text(result),
                                       previous=data["previous"],
                                       sources=[t["memoryId"] for t in data["exchanges"]])
                self.usage.append(result["usage"])
                return result
            assert "max_output_tokens" not in body
            names = {tool["name"] for tool in body.get("tools", [])}
            assert names <= ({"read_memory", "memory_tree", "search_memory", "progress", "task"}
                             if self.arm == "brain" else set())
            if self.history is None:
                self.history = sum(m["role"] == "user" for m in messages) - 1
                if self.arm == "brain":
                    assert messages[-1] == dict(role="user", content=self.text)
                    self.displaced = self.number - 1 - self.history
                    refs = [m["content"] for m in messages if m["role"] in ("system", "developer")
                            and m["content"].startswith("Earlier memories: ")]
                    summaries = [m for m in messages if m["content"].startswith("Earlier conversation summary [")]
                    if not summaries:
                        assert bool(refs) == bool(self.displaced), (refs, self.displaced)
                    else:
                        assert self.displaced > 0 and len(summaries) == 1
                    if refs:
                        keys = refs[0].split()[2:]
                        if summaries:
                            assert 1 <= len(keys) <= min(8, self.displaced)
                        else:
                            assert len(keys) == min(8, self.displaced)
                        assert all(k.startswith("m") and k[1:].isdigit() for k in keys)
            self.observe_results(body["input"])
            if self.live:
                result = automatic_response(body)
            else:
                answer = dict(content="OK")
                if self.arm == "brain" and self.displaced and all(r.get("summary") for r in self.rounds):
                    answer = call("search_memory", query="Ibis AND (ring OR release)")
                result = completed(MODEL, answer)
            self.observe_response(result)
            self.rounds[-1].update(trace(body, messages, result))
            self.rounds[-1].update(
                references=sum("m" in str(i["output"]) and "/c" in str(i["output"])
                               for i in body["input"] if i["type"] == "function_call_output"),
                visible=[i["name"] for i in body["input"] if i["type"] == "function_call"],
                cues=[m["content"][:80] for m in messages if m["content"].startswith("Earlier tool results:")],
                emitted=[i["name"] for i in result["output"] if i["type"] == "function_call"],
                summaries=sum(m["content"].startswith("Earlier conversation summary [") for m in messages))
            self.usage.append(result["usage"])
            self.tools.extend(i["name"] for i in result["output"] if i["type"] == "function_call")
            if result["status"] != "completed":
                raise RuntimeError(result["status"])
            return result
        except Exception as exc:
            self.error = exc
            return completed(MODEL, dict(content="Stopped"))


def submit(api, arm, sid, key, text):
    if arm == "managed":
        rid = api("run/submit", sessionId=sid, input={"value": text}, idempotencyKey=key)["runId"]
    else:
        api("brain/send", conversationId=sid, eventId=key, text=text)
    deadline = time.monotonic() + 300
    while time.monotonic() < deadline:
        if arm == "managed":
            item = api("run/get", runId=rid)
            if item["state"] == "completed":
                return item["result"], rid
        else:
            item, = api("brain/history", conversationId=sid, eventId=key)
            if item["state"] == "handled":
                return item["reply"], item["runId"]
        if item["state"] not in ("queued", "running", "resuming", "suspended"):
            raise RuntimeError((key, item["state"], item.get("reason")))
        time.sleep(.05)
    raise TimeoutError(key)


def benchmark(api, relay, seed):
    arm = relay.arm
    if arm == "managed":
        work = dict(row("solve", "Managed Agent", "", [route("done", "Done", "ret")]),
                    model="check", instructions=ROLE, history=True, tools=[], value=ref("ports.entry.done"))
        publish(api, typed_graph("baseline", [work, ret("ret", "ports.solve.done")]))
        sid = api("session/start", workflow="baseline")["sessionId"]
    else:
        api("brain/setup", model="check", profile="none", identity="Atlas", instructions=ROLE)
        sid = "work"
    pressure = False
    for n, (kind, text, target) in enumerate(turns(seed), 1):
        relay.start(n, text)
        start = time.monotonic()
        answer, rid = submit(api, arm, sid, f"turn-{n}", text)
        elapsed = time.monotonic() - start
        if relay.error:
            raise relay.error
        assert relay.usage and relay.history is not None
        if not relay.live and relay.displaced:
            search, = [s for r in relay.rounds for s in r["searches"]]
            assert search["ids"] and not search.get("error"), search
        compactions = [(r["provenance"] or {}).get("compaction") for r in records(api, rid)]
        omitted = sum(c["omittedMessages"] for c in compactions if c)
        pressure |= bool(omitted if arm == "managed" else relay.displaced)
        result = dict(model=MODEL, arm=arm, seed=seed, turn=n, kind=kind, live=relay.live,
                      history=relay.history, displaced=relay.displaced, omitted=omitted,
                      rounds=relay.rounds, calls=len(relay.usage), tools=dict(Counter(relay.tools)), seconds=round(elapsed, 3),
                      input=sum(u["input_tokens"] for u in relay.usage),
                      cached=sum((u.get("input_tokens_details") or {}).get("cached_tokens", 0) for u in relay.usage),
                      output=sum(u["output_tokens"] for u in relay.usage))
        if relay.live:
            result.update(correct=answer.strip() == target, answer=answer, expected=target)
        if relay.live:
            with open("audit.jsonl", "a") as log:
                print(json.dumps(result), file=log)
        for row in relay.rounds:
            for field in ("recent", "previous", "toolText", "summaryText"):
                row.pop(field, None)
        print(json.dumps(result), flush=True)
    assert pressure, "No observable history removal"


def run(args):
    relay = Relay(args.live, args.arm)
    with tempfile.TemporaryDirectory() as folder:
        state = Path(folder)
        with provider(state, chat=relay.send, window=None) as (config, _):
            path = Path(config["ORUX_MODEL_PROFILES"])
            profile, = json.loads(path.read_text())
            profile.update(Model=MODEL, ReasoningEffort="low", ChatSimulator=False)
            profile["Workflows"].append("baseline")
            path.write_text(json.dumps([profile]))
            config.update(ORUX_REQUEST_BYTES=str(REQUEST_BYTES), Limits__ProviderSeconds="120")
            with host(state, True, configuration=config) as api:
                benchmark(api, relay, args.seed)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--arm", choices=["brain", "managed"], required=True)
    parser.add_argument("--seed", type=int, default=301)
    parser.add_argument("--live", action="store_true")
    args = parser.parse_args()
    if args.live and not os.getenv("ORUX_TESTING_OPENAI_KEY"):
        parser.error("Missing evaluation key")
    run(args)
