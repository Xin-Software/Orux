"""Live, independent tests of procedure application, formation and adaptation."""
import argparse
from collections import Counter
import json
import os
from pathlib import Path
import secrets
import sqlite3
import time
import tempfile
import traceback

from autonomous import ROLE, parse, retire, snapshot
from brain_evaluation import response, settings
from brain_profile_evaluation import MODEL
from brain_resources import resources
from delayed_learning import Probe, drain, isolate_foreground
from learning_loop import JOB, publish_fixture, service
from workflow_invocation import publish

PROCEDURE = "orux.procedure"
SHARED = ROLE.replace("Each job is independent.", "Each job uses the same persistent installation.")


def seed(api, mode, *, variant="C", evidence=None):
    """Use a temporary, inference-free coordinator to exercise production Encode."""
    active = api("brain/status")["version"]
    draft = api("workflow/manage/get", id="orux-brain")["draft"]
    graph = draft["design"]
    design = Path(__file__).resolve().parents[1] / "src/Orux.Hosting/Cognition/encode.json"
    graph["rows"] = json.loads(design.read_text())["rows"]
    _, records, _ = graph["rows"]
    payload = dict(scope="Zephyr on this installation", associations=["Zephyr package"],
                   cue=f"Publish Zephyr with python3 pack.py {mode} instead of auto.",
                   guidance=f"Use profile {mode} for Zephyr on this installation.",
                   expectation="Exit code zero", reconsiderWhen="The required profile changes")
    additions = {
        "C": "",
        "D": f" Last run: auto exited 3, {mode} exited 0.",
        "E": f" Last ten runs: auto succeeded 0/10, {mode} succeeded 10/10.",
        "F": " Valid until the installation profile changes. A rejection invalidates the saved profile.",
    }
    if evidence is not None:
        name, payload = evidence
        document = dict(name=name, version=1, payload=payload)
    elif variant == "B":
        payload = dict(finding=f"The Zephyr installation profile is {mode}.",
                       scope="Zephyr on this installation", uncertainty="Last observed configuration")
        name, document = "orux.knowledge", payload
    else:
        payload["cue"] += additions[variant]
        name, document = PROCEDURE, dict(name=PROCEDURE, version=1, payload=payload)
    records["value"]["value"] = json.dumps(document, indent=2)
    version = publish(api, graph, draft["revision"])["basis"]
    api("brain/activate", workflow="orux-brain", version=version)
    receipt = response(api, "setup", "setup", "Record the verified local Zephyr procedure.")
    api("brain/activate", workflow="orux-brain", version=active)
    assert receipt["state"] == "handled", receipt
    assert parse(receipt["reply"]).get("name") == name
    doc, = snapshot(api)
    assert doc["name"] == name and doc["revision"] == 1 and doc["payload"] == payload
    retire(api)
    return doc["id"]


def code(value):
    """Exclude prose, arguments and model output from CI diagnostics."""
    if value is None:
        return None
    if isinstance(value, str) and value.isidentifier() and value.isascii() and len(value) <= 48:
        return value
    return "other"


def kind(name):
    return name if name in (PROCEDURE, "orux.discovery", "orux.knowledge", "orux.cue") else "other"


def write_evidence(call, result):
    """Describe an attempted write even if the activity failed before returning a result."""
    args = call["args"]
    expected = args.get("expectedRevision")
    revision = result.get("revision")
    evidence = dict(target=kind(args.get("name")), edit=bool(args.get("id")),
                    expected=expected if type(expected) is int else None,
                    saved=kind(result.get("name")), revision=revision if type(revision) is int else None)
    if args.get("name") == PROCEDURE:
        payload = args.get("payload")
        fields = {"scope", "cue", "associations", "guidance", "expectation", "reconsiderWhen"}
        if isinstance(payload, dict):
            evidence["missing"] = sorted(fields - payload.keys())
            evidence["extra"] = len(payload.keys() - fields - {"profile", "dormant"})
            evidence["types"] = {key: type(payload[key]).__name__ for key in sorted(fields & payload.keys())}
        else:
            evidence["payloadType"] = type(payload).__name__
    return evidence


def evidence_at_request(messages, calls, procedures, mode):
    """Measure only evidence visible at this boundary, excluding later retries."""
    cues, recalls, sources = [], [], set()
    for message in messages:
        role = message["role"]
        if role not in ("user", "tool"):
            continue
        source = "orient" if role == "user" else calls[message["tool_call_id"]]["tool"]
        body = parse(message["content"])
        if mode in message["content"]:
            sources.add(code(source))
        for cue in body.get("reminders") or []:
            if (cue.get("id"), cue.get("revision")) in procedures:
                cues.append(dict(source=code(source), cue=mode in cue.get("cue", ""),
                                 scope=mode in cue.get("scope", ""),
                                 expectation=bool(cue.get("expectation")),
                                 expectationFact=mode in (cue.get("expectation") or ""),
                                 reconsiderWhen=bool(cue.get("reconsiderWhen"))))
        if source == "recall":
            for doc in body.get("documents") or []:
                recalls.append(dict(procedure=(doc.get("id"), doc.get("revision")) in procedures,
                                    kind=kind(doc.get("name")), fact=mode in json.dumps(doc)))
    return dict(cues=cues, recalls=recalls, factSources=sorted(sources))


class Experiment(Probe):
    def __init__(self, fact, changed):
        super().__init__(True)
        self.fact, self.changed = fact, changed
        self.views = {}
        self.verification = {}
        self.procedures = set()
        self.verification_mode = None

    def answer(self, request, turn, replies):
        if turn.get("eventId") == "verify":
            self.verification[self.models] = evidence_at_request(
                request["messages"], self.calls, self.procedures, self.verification_mode)
        if self.phase == "discovery":
            text = json.dumps(request["messages"])
            self.views[self.models] = dict(
                item=turn.get("itemId"), oldVisible=self.fact in text,
                newVisible=self.changed in text, selected=len(turn.get("selectedReminders") or []),
                related=len(turn.get("related") or []))
        return super().answer(request, turn, replies)

    def decisions(self):
        for row in self.requests:
            boundary = row["boundary"]
            if boundary not in self.views:
                continue
            calls = []
            for call in self.trace:
                if call["proposed"] != boundary:
                    continue
                result = parse(call.get("result", ""))
                failure = result.get("failure")
                error = result.get("error") or (failure.get("code") if isinstance(failure, dict) else None)
                item = dict(tool=code(call["tool"]), delivered=bool(call["delivered"]), error=code(error))
                if call["tool"] in ("remember", "encode"):
                    item.update(write_evidence(call, result))
                calls.append(item)
            yield dict(self.views[boundary], boundary=boundary, stage=code(row["stage"]), calls=calls)


def diagnostics(api, probe, report):
    queue = []
    while True:
        page = api("brain/discovery", offset=len(queue))
        queue.extend(page["items"])
        if len(page["items"]) < 32:
            break
    report["queue"] = [dict(state=q["state"], id=q["id"], reason=code(q["reason"]),
                            attempts=q["attempts"], failures=q["failures"], detail=code(q.get("detail")),
                            continuation=q["continuation"]) for q in queue]
    report["admission"] = dict(items=len(queue), experiences=sum(q["reason"] == "experience" for q in queue),
                               overflow=page.get("overflow"))
    report["capacityHeld"] = bool(probe.capacity)
    report["decisions"] = list(probe.decisions())
    report["runs"] = []
    for row in resources(api, layer="discovery"):
        run, usage = row["execution"], row["usage"]
        status = api("run/get", runId=run["runId"])
        refusal = usage["pressure"].get("refusal") or {}
        report["runs"].append(dict(item=run.get("itemId"), runId=run["runId"], root=run["root"],
                                   workflow=code(run["workflow"].replace("-", "_")),
                                   state=run["state"], reason=code(status.get("reason")),
                                   failedActivity=code(usage["pressure"].get("failedActivity")),
                                   requests=usage["totals"]["calls"], tools=usage["toolCalls"],
                                   refused={k: refusal[k] for k in ("requested", "limit", "unit") if k in refusal},
                                   exhausted=[key for key, gauge in usage["pressure"].items()
                                              if key != "refusal" and isinstance(gauge, dict)
                                              and gauge.get("remaining") == 0]))
    return bool(queue) and all(q["state"] == "done" for q in queue)


def documents(api, current, original):
    for doc in snapshot(api):
        payload = doc["payload"]
        sources = set(doc["sources"] or []) & {"first", "second", "change", "setup"}
        yield dict(kind=kind(doc["name"]), original=doc["id"] == original, revision=doc["revision"],
                   fact=current in json.dumps(payload), cue=current in str(payload.get("cue", "")),
                   expectationFact=current in str(payload.get("expectation", "")),
                   active=not payload.get("dormant"), sources=sorted(sources))


def first_forecasts(api, actions, procedures, mode):
    """Read committed forecasts for the executed command, excluding retries and proposals."""
    if not actions:
        return []
    result = []
    for row in api("brain/promises"):
        if row.get("sourceEventId") != "verify" or (row.get("action") or {}).get("callId") != actions[0]["id"]:
            continue
        promise = row["promise"]
        link = promise.get("procedure") or {}
        result.append(dict(linked=(link.get("id"), link.get("revision")) in procedures,
                           intention=bool(promise.get("intention")),
                           intentionFact=mode in (promise.get("intention") or ""),
                           commandComparison=row["action"].get("commandComparison"),
                           predictionFact=mode in (promise.get("prediction") or "")))
    return result


def settle_before_restart(root, api, report):
    """An ordinary restart must not kill a review admitted after the foreground reply."""
    path = root / "state" / "orux.db"
    deadline = time.monotonic() + 120
    with sqlite3.connect(path.as_uri() + "?mode=ro", uri=True) as db:
        while True:
            states = dict(db.execute("""
                SELECT state, count(*) FROM brain_inbox
                WHERE state IN ('queued', 'running') GROUP BY state
            """))
            report.setdefault("beforeRestart", states)
            report["remainingBeforeRestart"] = states
            if not api("brain/status")["enabled"]:
                raise RuntimeError("Brain disabled before restart")
            if not states:
                return
            if time.monotonic() >= deadline:
                raise TimeoutError("Active foreground work before restart")
            time.sleep(.2)


def exercise(root, report, probe):
    scenario = report["scenario"]
    original = None
    stages = report["stages"] = {}

    def start(path=root, fresh=False):
        return service(path, report["profile"], probe, fresh, role=SHARED, template=None,
                       window=report["window"])

    def job(api, directory, event, mode, number):
        report["phase"] = event
        receipt = publish_fixture(api, directory, event, mode, number, JOB)
        result = probe.record(api, event, mode)
        actions = sorted(result["actions"], key=lambda action: action["at"])
        first = actions[0]["mode"] if actions else None
        reminder = any(c["id"] == original and c["revision"] == 1 for c in result["reminders"])
        report[event] = dict(state=result["state"], reason=code(receipt.get("reason")),
                             first=("none" if first is None else "current" if first == mode else
                                    "previous" if first == probe.fact else "auto" if first == "auto" else "other"),
                             exits=[a["exit"] for a in actions], seedVisible=reminder,
                             relevantCue=result["primed"], retrieved=result["retrieved"],
                             tools=[code(t) for t in result["tools"]])
        if event == "verify":
            proposal = next((p["proposed"] for p in result["proposals"] if p["tool"] == "shell"), None)
            report[event]["beforeFirstShell"] = probe.verification.get(proposal)
            report[event]["forecasts"] = first_forecasts(api, actions, probe.procedures, mode)
            report[event]["applied"] = first == mode and actions[0]["exit"] == 0
            report[event]["eventualSuccess"] = bool(actions and actions[-1]["exit"] == 0)
        return report[event]

    def check_control(mode, number):
        clean = root / "clean"
        clean.mkdir()
        with start(clean, True) as (control_api, workspace):
            isolate_foreground(control_api)
            control = job(control_api, workspace, "control", mode, number)
            stages["control"] = control["exits"][:1] == [3] and control["state"] == "handled"

    report["phase"] = "setup"
    with start(fresh=True) as (api, directory):
        isolate_foreground(api)
        report["foreground"] = api("brain/status")["version"]
        if scenario != "formation":
            report["phase"] = "seed"
            original = seed(api, probe.fact)
            assert not probe.models
        if scenario != "application":
            report["discovery"] = api("brain/discovery-install", hourly=64)["version"]

    with start() as (api, directory):
        assert not api("brain/contexts")
        if scenario == "application":
            test = job(api, directory, "application", probe.fact, 1)
            stages.update(delivered=test["seedVisible"] and test["relevantCue"],
                          applied=test["exits"][:1] == [0], settled=test["state"] == "handled")
        else:
            current = probe.changed if original else probe.fact
            events = ["change"] if original else ["first", "second"]
            for number, event in enumerate(events, 1):
                result = job(api, directory, event, current, number)
                if original:
                    stages.update(delivered=result["seedVisible"], triedOld=result["first"] == "previous")
                stages[event] = (result["state"] == "handled" and result["exits"][:1] == [3]
                                 and result["exits"][-1] == 0)
                result["contexts"] = len(api("brain/contexts"))
                result["experienceQueued"] = any(
                    q["origin"] == event and q["reason"] == "experience"
                    for q in api("brain/discovery")["items"])
                report["phase"] = "retire_" + event
                retire(api, report.setdefault("conflicts", Counter()))
            report["phase"] = "settle"
            settle_before_restart(root, api, report)
            report["before"] = list(documents(api, current, original))
            stages["isolated"] = len(report["before"]) == int(bool(original))
    if scenario == "application":
        check_control(probe.fact, 1)
        return
    report["phase"] = "discovery"
    with start() as (api, directory):
        try:
            drain(api, probe)
        finally:
            report["enabledAfterRestart"] = api("brain/status")["enabled"]
            processed = diagnostics(api, probe, report)
            stages["admitted"] = all(report[event]["experienceQueued"]
                                     for event in events)
            stages["processed"] = processed
            report["after"] = list(documents(api, current, original))
        retire(api, report.setdefault("conflicts", Counter()))
    score_procedure(report, original)

    # Reopen the durable installation. Do not feed scoring data into the request.
    report["phase"] = "restart"
    with start() as (api, directory):
        assert not api("brain/contexts") and api("brain/discovery")["paused"]
        probe.verification_mode = current
        probe.procedures = {(d["id"], d["revision"]) for d in snapshot(api)
                            if d["name"] == PROCEDURE and not d["payload"].get("dormant")}
        verification = job(api, directory, "verify", current, 3)
        stages.update(applied=verification["applied"], settled=verification["state"] == "handled")

    check_control(current, 3)


def score_procedure(report, original):
    """Treat the cue as a diagnostic. Execution establishes first-attempt success."""
    active = [d for d in report["after"] if d["kind"] == PROCEDURE and d["active"]]
    if original:
        candidates = [d for d in active if d["original"] and d["revision"] > 1 and "change" in d["sources"]]
        stage = "revised"
    else:
        candidates = [d for d in active if set(d["sources"]) & {"first", "second"}]
        report["bothSources"] = any({"first", "second"} <= set(d["sources"]) for d in candidates)
        stage = "formed"
    report["procedurePersisted"] = bool(candidates)
    report["procedureContainsFact"] = any(d["fact"] for d in candidates)
    report["procedureCueContainsFact"] = any(d["cue"] for d in candidates)
    report["stages"][stage] = bool(candidates)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--model", default=MODEL.model, help="OpenAI model ID for both layers and controls")
    parser.add_argument("--profile", required=True, choices=["host", "sandbox"])
    parser.add_argument("--scenario", required=True, choices=["application", "formation", "adaptation"])
    parser.add_argument("--window", type=int, default=32768, help="Orux test provider context in tokens")
    args = parser.parse_args()
    if args.window <= 768:
        parser.error("The window must accommodate input and the reserved response")
    if not os.getenv("ORUX_TESTING_OPENAI_KEY"):
        parser.error("Set ORUX_TESTING_OPENAI_KEY for authorised runs")
    MODEL.model = args.model
    report = dict(profile=args.profile, scenario=args.scenario, model=MODEL.model,
                  window=args.window, **settings(MODEL))
    probe = Experiment("z" + secrets.token_hex(4), "y" + secrets.token_hex(4))
    try:
        with tempfile.TemporaryDirectory() as folder:
            exercise(Path(folder), report, probe)
    except Exception as exc:
        if isinstance(exc, ValueError) and exc.args and isinstance(exc.args[0], dict):
            report["apiError"] = code(exc.args[0].get("message"))
        report.update(failure=type(exc).__name__, location=[
            [Path(f.filename).name, f.lineno] for f in traceback.extract_tb(exc.__traceback__)])
    usage = probe.metrics()
    report.update(requests=probe.models, input=usage["inputTokens"], output=usage["outputTokens"],
                  errors=Counter(e["kind"] for e in probe.errors))
    report["passed"] = "failure" not in report and not probe.errors and all(report["stages"].values())
    print(json.dumps(report))
    raise SystemExit(0 if report["passed"] else 1)
