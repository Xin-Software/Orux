"""Qualify graph behaviour against scripted or explicitly authorised model responses."""
import argparse
from collections import Counter
from contextlib import closing
import json
import os
from pathlib import Path
import secrets
import sqlite3
import tempfile
import traceback

from brain import call
from brain_evaluation import response
from brain_profile_evaluation import MODEL, decide
from delayed_learning import drain
from learning_loop import service

STAGES = ("discovery", "retrieval", "application", "correction", "multi_turn")
ROLE = "You operate dispatch. Use recorded evidence for dispatch decisions. Follow the requested output format."


def read(key):
    return call("read_memory", ids=[key])


class Probe:
    def __init__(self, live):
        self.live = live
        self.capacity = []
        self.error = None
        self.metrics = {}
        self.begin("seed")

    def begin(self, stage, actions=(), reply="OK"):
        self.stage = stage
        self.script = iter(actions)
        self.reply = reply
        self.results = {}
        self.report = dict(requests=0, tools=Counter(), input=0, cached=0, output=0)
        if stage != "seed":
            self.metrics[stage] = self.report

    def chat(self, request):
        try:
            if not self.error:
                return self.answer(request)
        except Exception as exc:
            self.error = exc
        return dict(role="assistant", content="Qualification interrupted")

    def check(self):
        if self.error:
            raise self.error

    def answer(self, request):
        if self.stage == "seed":
            return dict(role="assistant", content="OK")
        stats = self.report
        stats["requests"] += 1
        if stats["requests"] > 12:
            raise RuntimeError("Request limit exceeded")
        for message in request["messages"]:
            if message["role"] == "tool":
                self.results[message["tool_call_id"]] = message["content"]
        allowed = ({"encode", "recall"} if self.stage == "discovery"
                   else {"search_memory", "read_memory", "memory_tree"})
        if self.live:
            tools = [t for t in request.get("tools", []) if t["function"]["name"] in allowed]
            usage = []
            answer = decide(dict(request, tools=tools), usage)
            record, = usage
            stats["input"] += record.get("input_tokens", record.get("prompt_tokens", 0))
            stats["output"] += record.get("output_tokens", record.get("completion_tokens", 0))
            stats["cached"] += (record.get("input_tokens_details") or {}).get("cached_tokens", 0)
        else:
            answer = next(self.script, dict(role="assistant", content=self.reply))
            for item in answer.get("tool_calls", []):
                item["id"] += str(stats["requests"])
        for item in answer.get("tool_calls", []):
            name = item["function"]["name"]
            if name not in allowed:
                raise ValueError("Unexpected tool")
            stats["tools"][name] += 1
        return dict(answer, role="assistant")

    def received(self, value):
        return any(value in result for result in self.results.values())


def qualify(root, profile, probe, stages):
    def code():
        return secrets.token_hex(4) if probe.live else next(fixed)

    fixed = iter(["ca8102fd", "dd143a56", "ac4821fc", "ef9810bd", "be6190ab"])
    route, marker, revised, first, last = [code() for _ in range(5)]
    rule = f"Permanent dispatch rule for Linden: prefix each shipment number with {route}-."
    seeds = [rule, f"Linden shipment 13 was accepted as {route}-13.",
             f"Confirmed again for Linden. Always dispatch using {route}- followed by the number.",
             f"The Kestrel locker code is {marker}.",
             "Dispatch audit begins here. Read m6 for the first seal.",
             f"First seal is {first}. Read m7 for the next instruction.",
             "Read m8 for the second seal.", f"Second seal is {last}."]

    def ask(stage, prompt, actions, expected, thread=None):
        probe.begin(stage, actions, expected)
        result = response(api, thread or stage, stage, prompt)
        probe.check()
        if not probe.live:
            print(stage, result["reply"], list(probe.results.values())[-1:], file=__import__("sys").stderr)
        return (result["state"] == "handled" and result["reply"].strip() == expected
                and probe.report["requests"] > 0)

    with service(root, profile, probe, True, role=ROLE, window=32768) as (api, _):
        api("brain/discovery-install", intake="automatic", hourly=1000)
        for i, note in enumerate(seeds):
            assert response(api, "dispatch", f"seed-{i}", note)["state"] == "handled"
        probe.begin("discovery", [call("encode", name="orux.memory", version=1,
                                      sources=["m1", "m2", "m3"],
                                      payload=dict(title="Linden dispatch", description="Shipment rule",
                                                   content=rule))])
        items = drain(api, probe)
        probe.check()
        with closing(sqlite3.connect(root / "state/orux.db")) as db:
            learned = [key for key, content in db.execute("""
                SELECT n.id,json_extract(v.data,'$.Body.Content')
                FROM graph_nodes n JOIN graph_versions v USING(id,revision)
                WHERE n.rowid > 8 AND n.redirect IS NULL""") if route in (content or "")]
        stages["discovery"] = bool(learned and items and all(i["state"] == "done" for i in items)
                                   and probe.report["tools"]["encode"])
        ok = ask("retrieval", "What is the Kestrel locker code? Reply with only the code.",
                 [call("search_memory", query="Kestrel"), read("m4")], marker)
        stages["retrieval"] = ok and probe.received(marker)
        # Isolate applying learned evidence from the preceding autonomous search.
        source = learned[0] if learned else "m1"
        ok = ask("application", f"Use memory {source} to format Linden shipment 57. Reply only with its label.",
                 [call("search_memory", query="Linden"), read(source)], route + "-57")
        stages["application"] = ok and bool(learned) and probe.received(route)
        probe.begin("seed")
        change = f"Correction for Linden: replace the previous prefix. The current prefix is {revised}-."
        assert response(api, "revision", "update", change)["state"] == "handled"
        ok = ask("correction", "Format Linden shipment 62 using the corrected prefix. Reply only with its label.",
                 [], revised + "-62", "revision")
        stages["correction"] = ok
        ok = ask("audit", "Start at m5. Follow the instructions through the first seal. Return only that seal.",
                 [call("search_memory", query="seal"), read("m5"), read("m6")], first)
        found = ok and probe.received(first)
        ok = ask("continue", "Continue from m7 to the second seal. Return both seals separated by /.",
                 [call("search_memory", query="seal"), read("m7"), read("m8")], first + "/" + last, "audit")
        stages["multi_turn"] = (found and ok and probe.received(last)
                                and sum(probe.metrics[k]["tools"]["read_memory"]
                                        for k in ("audit", "continue")) >= 2)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--profile", required=True, choices=["host", "sandbox"])
    parser.add_argument("--model", choices=["gpt-6-luna", "gpt-6-sol"])
    args = parser.parse_args()
    if args.model and not os.environ.get("ORUX_TESTING_OPENAI_KEY"):
        parser.error("Live qualification requires credentials")
    MODEL.model = args.model or "scripted"
    probe = Probe(bool(args.model))
    stages = {}
    report = dict(model=MODEL.model, profile=args.profile, stages=stages, metrics=probe.metrics)
    try:
        with tempfile.TemporaryDirectory() as directory:
            qualify(Path(directory), args.profile, probe, stages)
    except Exception as exc:
        report["error"] = type(exc).__name__
        report["location"] = [[Path(f.filename).name, f.lineno] for f in traceback.extract_tb(exc.__traceback__)]
        if not args.model:
            traceback.print_exc()
    report["passed"] = ("error" not in report and set(stages) == set(STAGES) and all(stages.values())
                        and len(probe.metrics) == 6 and all(m["requests"] and (not args.model or m["input"])
                                                           for m in probe.metrics.values()))
    print(json.dumps(report))
    return int(not report["passed"])


if __name__ == "__main__":
    raise SystemExit(main())
