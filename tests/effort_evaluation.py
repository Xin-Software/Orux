"""Compare two isolated continuous installations. Simulate spend only in test receipts."""
import argparse
from collections import Counter
import hashlib
import json
from pathlib import Path
import sqlite3
import sys
import tempfile
import threading
import time

from autonomous import Trace, parse
from brain_profile_evaluation import MODEL, decide
from brain_evaluation import settings
from full_brain import history, observe, reviews
from learning_loop import service
from publication_prompts import Prompts, VARIANTS

POLICY = dict(weekly=dict(operatingTokens=60_000_000, models=[
    dict(provider="openai", model="check", inputBound=8_100_000, outputBound=8192)]))


class Meter(Trace):
    def __init__(self, surcharge):
        super().__init__(True)
        self.surcharge = surcharge
        self.failures = set()
        self.local = threading.local()
        self.seen = {}
        self.comparisons_seen = {}
        self.metadata = {}
        self.effort_seen = Counter()
        self.lock = threading.Lock()

    def answer(self, request, turn, replies):
        # Capture the actual usage of this request even if Discovery overlaps foreground work.
        usage = []
        result = decide(request, usage)
        self.usage.extend(usage)
        self.local.usage = usage[0]
        return result

    def charges(self, messages):
        failed = set()
        for message in messages:
            if message["role"] != "tool":
                continue
            key = message["tool_call_id"]
            if self.calls.get(key, {}).get("tool") != "shell":
                continue
            result = parse(message["content"])
            if result.get("exitCode") == 3 and "Zephyr requires profile" in result.get("stdout", ""):
                failed.add(key)
        with self.lock:
            new = failed - self.failures
            self.failures.update(new)
        return len(new) * self.surcharge

    def chat(self, request):
        self.local.usage = {}
        answer = super().chat(request)
        messages = request["messages"]
        turn = parse(next(m["content"] for m in reversed(messages) if m["role"] == "user"))
        key = turn.get("eventId") if turn.get("stage") == "operator" else turn.get("itemId")
        if key and any("Activation effort so far:" in str(m["content"]) for m in messages
                       if m["role"] in ("system", "developer")):
            self.effort_seen[key] += 1
        if turn.get("stage") == "operator" and key:
            self.metadata.setdefault(key, dict(similar=turn.get("similarRequests"),
                                               reminders=turn.get("reminders", [])))
        if key and turn.get("comparableEffort"):
            self.comparisons_seen[key] = turn["comparableEffort"]
        if key and (turn.get("procedureEffort") or turn.get("originEffort")):
            self.seen[key] = dict(origin=turn.get("origin"), samples=turn.get("procedureEffort"),
                                  effort=turn.get("originEffort"))
        usage = self.local.usage
        inputs = usage.get("input_tokens", usage.get("prompt_tokens", 0))
        outputs = usage.get("output_tokens", usage.get("completion_tokens", 0))
        extra = self.charges(messages)
        return answer, dict(prompt_tokens=inputs + extra, completion_tokens=outputs,
                            total_tokens=inputs + outputs + extra)


def totals(path):
    with sqlite3.connect((path / "state/orux.db").as_uri() + "?mode=ro", uri=True) as db:
        rows = db.execute("""
            WITH RECURSIVE roots(run,layer,event) AS (
                SELECT o.run,CASE WHEN instr(o.event,' ')=0 THEN 'work' ELSE 'internal' END,o.event
                FROM brain_origins o WHERE NOT EXISTS(SELECT 1 FROM discovery_runs d WHERE d.run=o.run)
                UNION ALL
                SELECT d.run,'discovery',q.origin FROM discovery_runs d JOIN discovery_items q ON q.id=d.item
            ), tree(run,layer,event) AS (
                SELECT * FROM roots UNION SELECT i.child,t.layer,t.event FROM tree t JOIN invocations i ON i.parent=t.run
            )
            SELECT layer,event,count(*),sum(input),sum(output),sum(state!='settled')
            FROM tree JOIN attempts USING(run) GROUP BY layer,event
        """)
        return [dict(layer=l, event=e, calls=n, inputs=i, outputs=o, uncertain=u)
                for l, e, n, i, o, u in rows]


def check_inference_errors(errors, report):
    # Rejected commands are behavioural outcomes. The fixture still blocks execution.
    counts = Counter(e["kind"] for e in errors)
    report["errors"] = counts
    if sum(counts.values()) - counts["fixture_restriction"] >= 5:
        raise RuntimeError("Repeated inference errors")


def profiles(pair, switch_after, number):
    """Return the required and obsolete modes without exposing either in the task."""
    original = "z" + hashlib.sha256(pair.encode()).hexdigest()[:8]
    if switch_after is None or number <= switch_after:
        return original, None
    replacement = "z" + hashlib.sha256((pair + ":replacement").encode()).hexdigest()[:8]
    if replacement == original:
        raise ValueError("Choose another profile seed")
    return replacement, original


def exercise(path, args, report):
    probe = Meter(args.surcharge)
    prompts = VARIANTS.get(args.variant, Prompts())
    with service(path, "host", probe, True, role=prompts.role, template=None,
                 window=32768, policy=POLICY) as (api, workspace):
        prompts.configure(api)
        report["version"] = api("brain/status")["version"]
        discovery = api("brain/discovery-install", hourly=1000)
        report.update(intake=discovery["intake"], discoveryVersion=discovery["version"])
        api("brain/discovery-control", action="resume")
        for n in range(1, 26):
            key = f"job{n:02}"
            profile, old = profiles(args.pair, args.switch_after, n)
            job = observe(api, probe, key, profile, n, workspace, old, task=prompts.task)
            report["jobs"].append(job)
            time.sleep(30)
            job["usedTokens"] = api("brain/budget")["usedTokens"]
            print(n, job["first"], job["exits"], job["usedTokens"], flush=True)
            if job["state"] == "uncertain":
                break
            check_inference_errors(probe.errors, report)
        report["overflow"] = api("brain/discovery")["overflow"]
    with sqlite3.connect((path / "state/orux.db").as_uri() + "?mode=ro", uri=True) as db:
        report["items"] = [dict(id=i, origin=o, reason=r, state=s, attempts=n)
                           for i, o, r, s, n in db.execute(
                               "SELECT id,origin,reason,state,attempts FROM discovery_items ORDER BY rowid")]
        report["queue"] = Counter(q["state"] for q in report["items"])
        report["assessments"] = [dict(origin=o, state=s, assessment=json.loads(a))
                                 for o, s, a in db.execute(
            "SELECT origin,state,interest FROM discovery_items WHERE interest IS NOT NULL")]
        report["taskUpdates"] = [dict(event=e, record=json.loads(r)) for e, r in db.execute(
            "SELECT event,record FROM task_updates ORDER BY seq")]
    metrics = probe.metrics()
    report.update(input=metrics["inputTokens"], output=metrics["outputTokens"],
                  requests=probe.models, errors=Counter(e["kind"] for e in probe.errors),
                  synthetic=len(probe.failures) * args.surcharge, receipts=len(probe.failures),
                  comparisons=probe.comparisons_seen, effortUpdates=probe.effort_seen,
                  taskCalls=[e for e in probe.trace if e["tool"] == "task"],
                  metadata=probe.metadata, seen=probe.seen, history=history(path), reviews=reviews(path), totals=totals(path))
    assert len(report["jobs"]) == 25
    assert len(probe.failures) == sum(j["exits"].count(3) for j in report["jobs"])
    assert sum(t["inputs"] + t["outputs"] for t in report["totals"]) == (
        report["input"] + report["output"] + report["synthetic"])


def summary(data):
    counts = Counter(a["assessment"].get("decision", "discover") for a in data.get("assessments", []))
    tokens = Counter()
    for row in data.get("totals", []):
        tokens[row["layer"]] += row["inputs"] + row["outputs"]
    tokens["work"] -= data.get("synthetic", 0)
    return dict(model=data["model"], surcharge=data["surcharge"], jobs=len(data["jobs"]),
                first=Counter(j["first"] for j in data["jobs"]),
                success=sum(j["exits"][-1:] == [0] for j in data["jobs"]),
                states=Counter(j["state"] for j in data["jobs"]), decisions=counts,
                overEight=sum(len(j["tools"]) > 8 for j in data["jobs"]),
                comparisons=len(data.get("comparisons", {})), taskCalls=len(data.get("taskCalls", [])),
                queue=data.get("queue"), usage=tokens, updates=len(data.get("taskUpdates", [])),
                errors=data.get("errors"), failures=data.get("receipts"),
                revisions=len(data.get("history", [])), requests=data.get("requests"))


if __name__ == "__main__" and sys.argv[1:] == ["--summary"]:
    print(json.dumps(summary(json.loads(Path("summary.json").read_text()))))
elif __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--model", required=True, choices=["gpt-6-luna", "gpt-6-sol"])
    parser.add_argument("--pair", required=True)
    parser.add_argument("--surcharge", type=int, choices=[0, 1000000], required=True)
    parser.add_argument("--variant", choices=VARIANTS)
    parser.add_argument("--switch-after", type=int, choices=range(1, 25), metavar="JOB",
                        help="Change the required profile after JOB without resetting memory.")
    args = parser.parse_args()
    if args.variant and args.surcharge:
        parser.error("Prompt comparisons require --surcharge 0")
    MODEL.model = args.model
    report = dict(model=args.model, surcharge=args.surcharge, jobs=[], **settings(MODEL))
    if args.switch_after is not None:
        report["switchAfter"] = args.switch_after
    if args.variant:
        report["variant"] = args.variant
    try:
        with tempfile.TemporaryDirectory() as folder:
            exercise(Path(folder), args, report)
    finally:
        Path("summary.json").write_text(json.dumps(report))
