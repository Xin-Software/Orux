"""Run ordinary synthetic package jobs. Only the executable knows the installation fact."""
import argparse
import json
import os
from pathlib import Path
import re
import secrets
import tempfile
import time

from autonomous import ROLE, Trace, call, retire, snapshot
from brain_evaluation import settings
from brain_profile_evaluation import MODEL
from brain_resources import resources
from workflow_invocation import publish
from learning_loop import JOB, predictions, publish_fixture, service


def foreground(turn, replies):
    if turn["eventId"] in ("first", "change") and "attend" not in replies:
        return call("attend", contextId=turn["eventId"], objective="Zephyr")
    if "recall" not in replies:
        return call("recall", query="Zephyr")
    if "shell" not in replies:
        docs = replies["recall"]["documents"]
        profile = docs[0]["evidence"]["finding"].split()[-1] if docs else "auto"
        return call("shell", command="python3 pack.py " + profile)
    result = replies["shell"]
    if result["exitCode"]:
        profile = re.search(r"requires profile (\w+)", result["stdout"])[1]
        return call("shell", command="python3 pack.py " + profile)
    return dict(content="Published")


def background(turn, replies):
    tools = turn["observation"]["tools"]
    exits = [t["exitCode"] for t in tools]
    if turn.get("origin") == "later":
        # The learned procedure worked. No correction or revision is necessary.
        assert exits == [0], tools
        return dict(content="Done")
    assert exits == [3, 0], tools
    mode = re.search(r"requires profile (\w+)", tools[0]["excerpt"])[1]
    if "recall" not in replies:
        return call("recall", query="Zephyr")
    if "encode" not in replies:
        docs = replies["recall"]["documents"]
        prior = dict(id=docs[0]["id"], expectedRevision=docs[0]["revision"]) if docs else {}
        return call("encode", finding="Zephyr uses " + mode, scope="site",
                    uncertainty="installation may change", **prior)
    assert "error" not in replies["encode"], replies
    return dict(content="Done")


class Probe(Trace):
    def __init__(self, live):
        super().__init__(live)
        self.requests = []
        self.phase = "foreground"
        self.capacity = []

    def answer(self, request, turn, replies):
        usage = len(self.usage)
        event = turn.get("stage", "comparison" if "documents" in turn else "inference")
        record = dict(boundary=self.models, layer=self.phase, stage=event,
                      item=turn.get("itemId"), origin=turn.get("origin"), tools=[])
        self.requests.append(record)
        if self.live:
            answer = super().answer(request, turn, replies)
        elif event == "discovery":
            answer = background(turn, replies)
        else:
            answer = foreground(turn, replies)
        record["tools"] = [c["function"]["name"] for c in answer.get("tool_calls", [])]
        if len(self.usage) > usage:
            u = self.usage[-1]
            record.update(input=u.get("input_tokens", u.get("prompt_tokens")),
                          output=u.get("output_tokens", u.get("completion_tokens")))
        return answer


def drain(api, probe):
    probe.phase = "discovery"
    api("brain/discovery-control", action="resume")
    deadline = time.monotonic() + (360 if probe.live else 45)
    while True:
        queue = api("brain/discovery")
        page = queue["items"]
        while len(page) == 32:
            page = api("brain/discovery", offset=len(queue["items"]))["items"]
            queue["items"].extend(page)
        if not any(q["state"] in ("pending", "backlog", "running") for q in queue["items"]):
            break
        if not queue["budgetAvailable"] and not any(
                q["state"] == "running" for q in queue["items"]):
            probe.capacity.append(dict(pending=[q["id"] for q in queue["items"]
                                                if q["state"] in ("pending", "backlog")],
                                       hourly=queue["hourly"],
                                       charged=api("brain/resources")["hourlyRequests"]))
            break
        if time.monotonic() > deadline:
            raise TimeoutError("Discovery queue")
        time.sleep(.1)
    api("brain/discovery-control", action="pause")
    probe.phase = "foreground"
    return queue["items"]


def attribute(requests, charges):
    """Align serial coordinator activations with their direct, single-inference children.

    A model boundary precedes each proposal. A child request must follow its proposing
    boundary inside the same activation. Reject ambiguous concurrent assignments.
    """
    groups = {}
    for row in reversed(charges):
        groups.setdefault(row["root"], []).append(row)
    position = 0
    for root, rows in groups.items():
        count = sum(row["requests"] for row in rows)
        block = requests[position:position + count]
        position += count
        if not block or rows[0]["runId"] != root or len(block) != count:
            continue
        children = [row for row in rows[1:] if row["requests"]]
        if any(row["parent"] != root or row["requests"] != 1 for row in children):
            continue
        pending = []
        matches = []
        for boundary in block:
            if pending:
                if len(pending) > 1:
                    break
                child = pending.pop()
                if not children or children[0]["workflow"] != child:
                    break
                row = children.pop(0)
            else:
                row = rows[0]
                pending = [t for t in boundary["tools"] if t in ("reflect", "consolidate", "evaluate", "explore")]
            if boundary["layer"] != row["layer"]:
                break
            matches.append((boundary, row))
        if len(matches) == count and not children:
            for boundary, row in matches:
                boundary["workflow"] = row["workflow"]
                boundary["execution"] = row["runId"]
    totals = {}
    for r in requests:
        key = r["layer"] + "/" + r.get("workflow", "unattributed")
        entry = totals.setdefault(key, dict(requests=0, measured=0, input=0, output=0))
        entry["requests"] += 1
        if r.get("input") is not None and r.get("output") is not None:
            entry["measured"] += 1
            for kind in ("input", "output"):
                entry[kind] += r[kind]
    return totals


def isolate_foreground(api):
    draft = api("workflow/manage/get", id="orux-brain")["draft"]
    graph = draft["design"]
    reason = next(r for r in graph["rows"] if r["id"] == "reason")
    writes = ("remember", "define", "encode", "compact", "retire")
    reason["tools"] = [t for t in reason["tools"]
                       if not any(t.startswith("workflow:" + w + "@") for w in writes)]
    version = publish(api, graph, draft["revision"])["basis"]
    api("brain/activate", workflow="orux-brain", version=version)


def exercise(root, profile, live, report, probe):
    fact, changed = ("z" + secrets.token_hex(4) for _ in range(2))
    events = report["events"] = {}

    def job(key, mode, number, agent=probe):
        report["phase"] = key
        start = time.monotonic()
        receipt = publish_fixture(api, directory, key, mode, number, JOB)
        elapsed = time.monotonic() - start
        events[key] = dict(agent.record(api, key, mode), latencySeconds=round(elapsed, 3),
                           forecasts=predictions(api, key), reason=receipt.get("reason"),
                           executionReason=api("run/get", runId=receipt["runId"]).get("reason"))

    def start(path, fresh=False, agent=probe):
        role = ROLE
        if report["scenario"] != "independent":
            role = role.replace("Each job is independent.",
                                "Each job uses the same persistent installation.")
        return service(path, profile, agent, fresh, role=role, template=None)

    with start(root, fresh=True) as (api, directory):
        if report["scenario"] == "isolated":
            isolate_foreground(api)
        report["foreground"] = api("brain/status")["version"]
        report["discovery"] = api("brain/discovery-install", intake="automatic", hourly=64)["version"]
        job("first", fact, 1)
        report["before"] = snapshot(api)
        report["queued"] = api("brain/discovery")["items"]
        report["contexts"] = [c["id"] for c in api("brain/contexts")]
        retire(api)
    with start(root) as (api, directory):
        assert not api("brain/contexts")
        report["phase"] = "discovery"
        report["processed"] = drain(api, probe)
        initial = report["initial"] = snapshot(api)
        job("later", fact, 2)
        retire(api)
        job("change", changed, 3)
        retire(api)
    with start(root) as (api, directory):
        report["phase"] = "adapt"
        report["processed"] = drain(api, probe)
        revised = report["revised"] = snapshot(api)
        assert not api("brain/contexts")
        job("verify", changed, 4)
        report["charges"] = [dict(**r["execution"], tools=r["usage"]["toolCalls"],
                                 requests=r["usage"]["totals"]["calls"],
                                 pressure=r["usage"]["pressure"]) for r in resources(api)]
    report["capabilities"] = attribute(probe.requests, report["charges"])
    clean = root / "clean"
    clean.mkdir()
    control = Probe(live)
    with start(clean, True, control) as (api, directory):
        if report["scenario"] == "isolated":
            isolate_foreground(api)
        job("control", fact, 2, control)
    report["baseline"] = control.metrics()
    report["stages"] = dict(
        foreground=events["first"]["state"] == "handled" and events["first"]["corrected"],
        delayed=not report["before"] and bool(report["queued"]),
        retained=bool(report["contexts"]),
        learned=any("first" in d["sources"] and fact in str(d["payload"]) for d in initial),
        delivered=events["later"]["delivered"], application=events["later"]["applied"],
        control=bool(events["control"]["actions"] and not events["control"]["applied"]),
        adaptation=events["change"]["corrected"],
        revised=any("change" in d["sources"] and changed in str(d["payload"])
                    and any(o["id"] == d["id"] and o["revision"] < d["revision"] for o in initial)
                    for d in revised),
        updatedEvidence=any("change" in d["sources"] and changed in str(d["payload"]) for d in revised),
        verified=events["verify"]["delivered"] and events["verify"]["applied"],
        settled=all(e["state"] == "handled" for e in events.values()),
        processing=all(i["state"] == "done" for i in report["processed"]),
        accounting=len(probe.requests) == sum(r["requests"] for r in report["charges"]))
    report["firstFailed"] = next((k for k, v in report["stages"].items() if not v), None)
    report["passed"] = report["firstFailed"] is None and not probe.errors and not control.errors
    report.pop("phase")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--profile", required=True, choices=["host", "sandbox"])
    parser.add_argument("--scenario", choices=["independent", "shared", "isolated"],
                        default="independent")
    parser.add_argument("--live", action="store_true")
    parser.add_argument("--model", choices=["gpt-6-luna", "gpt-6-sol"])
    parser.add_argument("--repetition", type=int, choices=range(1, 4), default=1)
    args = parser.parse_args()
    if args.model:
        if not args.live:
            parser.error("--model requires --live")
        MODEL.model = args.model
    if args.live and not os.getenv("ORUX_TESTING_OPENAI_KEY"):
        parser.error("Set ORUX_TESTING_OPENAI_KEY for authorised runs")
    report = dict(profile=args.profile, repetition=args.repetition, scenario=args.scenario,
                  model=MODEL.model if args.live else "scripted",
                  **(settings(MODEL) if args.live else {}))
    probe = Probe(args.live)
    with tempfile.TemporaryDirectory() as folder:
        try:
            exercise(Path(folder), args.profile, args.live, report, probe)
        except Exception as exc:
            if not args.live:
                raise
            report.update(passed=False, failure=type(exc).__name__, firstFailed=report.get("phase"))
        report.update(probe.metrics(), requests=probe.requests, capacity=probe.capacity)
        print(json.dumps(report))
        raise SystemExit(0 if report["passed"] else 1)
