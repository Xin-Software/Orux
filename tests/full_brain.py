"""Live continuous Zephyr evaluation. Do not intervene in memory or scheduling."""
import argparse
from collections import Counter
import json
from pathlib import Path
import secrets
import sqlite3
import sqlite3
import tempfile
import time
import traceback

from autonomous import Trace
from brain_evaluation import settings
from brain_profile_evaluation import MODEL
from learning_loop import JOB, publish_fixture, service
from procedural_learning import SHARED, code, documents


def history(path):
    database = path / "state" / "orux.db"
    with sqlite3.connect(database.as_uri() + "?mode=ro", uri=True) as db:
        rows = db.execute('''
            SELECT d.id,v.revision,v.created,v.payload,l.evidence,v.links,l.activation
            FROM documents d JOIN document_versions v ON v.id=d.id
            LEFT JOIN learned_documents l ON l.id=v.id AND l.revision=v.revision
            WHERE d.personal=1 AND d.name='orux.procedure'
            ORDER BY v.rowid
        ''')
        return [dict(id=key, revision=rev, created=created, payload=json.loads(payload),
                     evidence=json.loads(evidence or '[]'), links=json.loads(links),
                     activation=activation)
                for key, rev, created, payload, evidence, links, activation in rows]


def reviews(path):
    database = path / "state" / "orux.db"
    with sqlite3.connect(database.as_uri() + "?mode=ro", uri=True) as db:
        rows = db.execute("""
            SELECT o.event,p.id,p.proposal,p.evaluation,b.reason,b.reply
            FROM brain_promises p JOIN brain_origins o ON o.run=p.source
            LEFT JOIN brain_inbox b ON b.event=' review '||p.id
            ORDER BY p.rowid
        """)
        return [dict(event=event, id=key, prediction=json.loads(body).get("prediction"),
                     desiredOutcome=json.loads(body).get("desiredOutcome"),
                     evaluation=evaluation, reason=reason, explanation=reply)
                for event, key, body, evaluation, reason, reply in rows]


def history(path):
    database = path / "state" / "orux.db"
    with sqlite3.connect(database.as_uri() + "?mode=ro", uri=True) as db:
        rows = db.execute('''
            SELECT d.id,v.revision,v.created,v.payload,l.evidence,v.links,l.activation
            FROM documents d JOIN document_versions v ON v.id=d.id
            LEFT JOIN learned_documents l ON l.id=v.id AND l.revision=v.revision
            WHERE d.personal=1 AND d.name='orux.procedure'
            ORDER BY v.rowid
        ''')
        return [dict(id=key, revision=rev, created=created, payload=json.loads(payload),
                     evidence=json.loads(evidence or '[]'), links=json.loads(links),
                     activation=activation)
                for key, rev, created, payload, evidence, links, activation in rows]


def reviews(path):
    database = path / "state" / "orux.db"
    with sqlite3.connect(database.as_uri() + "?mode=ro", uri=True) as db:
        rows = db.execute("""
            SELECT o.event,p.id,p.proposal,p.evaluation,b.reason,b.reply
            FROM brain_promises p JOIN brain_origins o ON o.run=p.source
            LEFT JOIN brain_inbox b ON b.event=' review '||p.id
            ORDER BY p.rowid
        """)
        return [dict(event=event, id=key, prediction=json.loads(body).get("prediction"),
                     desiredOutcome=json.loads(body).get("desiredOutcome"),
                     evaluation=evaluation, reason=reason, explanation=reply)
                for event, key, body, evaluation, reason, reply in rows]


def observe(api, probe, event, mode, number, workspace, old):
    before = list(documents(api, mode, None))
    receipt = publish_fixture(api, workspace, event, mode, number, JOB)
    result = probe.record(api, event, mode)
    actions = sorted(result["actions"], key=lambda a: a["at"])
    first = actions[0]["mode"] if actions else None
    forecasts = []
    for row in api("brain/promises"):
        if (not actions or row.get("sourceEventId") != event
                or (row.get("action") or {}).get("callId") != actions[0]["id"]):
            continue
        promise = row["promise"]
        forecasts.append(dict(intention=promise.get("intention"), prediction=promise["prediction"],
                              desiredOutcome=promise.get("desiredOutcome"),
                              procedure=promise.get("procedure"), linked=bool(promise.get("procedure")),
                              intentionFact=mode in (promise.get("intention") or ""),
                              predictionFact=mode in (promise.get("prediction") or ""),
                              comparison=row["action"].get("commandComparison")))
    return dict(event=event, expected=mode, attempts=[a["mode"] for a in actions],
                state=receipt["state"], reason=code(receipt.get("reason")),
                first="none" if first is None else "current" if first == mode else
                "auto" if first == "auto" else "old" if first == old else "other",
                exits=[a["exit"] for a in actions], forecasts=forecasts,
                tools=[code(t) for t in result["tools"]], contexts=len(api("brain/contexts")),
                before=before, retrieved=result["retrieved"], cue=result["primed"])


def run(path, report, tasks, old):
    path.mkdir()
    probe = Trace(True)
    report["jobs"] = []
    try:
        with service(path, args.profile, probe, True, role=SHARED,
                     template=None, window=32768) as (api, workspace):
            report["version"] = api("brain/status")["version"]
            api("brain/discovery-install", hourly=64)
            api("brain/discovery-control", action="resume")
            for event, mode, number in tasks:
                report["jobs"].append(observe(api, probe, event, mode, number, workspace, old))
                # Simulate time between requests. Never wait for a specific memory or queue result.
                time.sleep(30)
                queue = api("brain/discovery")
                report["jobs"][-1]["queue"] = Counter(q["state"] for q in queue["items"])
            report["after"] = list(documents(api, mode, None))
            report["hourlyRequests"] = api("brain/resources")["hourlyRequests"]
        report["history"] = history(path)
        report["reviews"] = reviews(path)
        report["history"] = history(path)
        report["reviews"] = reviews(path)
    except Exception as error:
        report.update(error=type(error).__name__, location=[
            [Path(f.filename).name, f.lineno] for f in traceback.extract_tb(error.__traceback__)])
    usage = probe.metrics()
    report.update(requests=probe.models, input=usage["inputTokens"], output=usage["outputTokens"],
                  errors=Counter(e["kind"] for e in probe.errors))


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--model", required=True)
    parser.add_argument("--profile", required=True, choices=["host", "sandbox"])
    args = parser.parse_args()
    MODEL.model = args.model
    original, changed = "z" + secrets.token_hex(4), "y" + secrets.token_hex(4)
    report = dict(profile=args.profile, model=args.model, window=32768, **settings(MODEL))
    tasks = [("first", original, 1), ("second", original, 2), ("third", original, 3),
             ("change", changed, 4), ("verify", changed, 5)]
    with tempfile.TemporaryDirectory() as root:
        for label, trials in [("continuous", tasks), ("clean3", tasks[2:3]), ("clean5", tasks[4:])]:
            report[label] = {}
            run(Path(root) / label, report[label], trials, original)
            print(json.dumps(report), flush=True)
            if report[label].get("error"):
                raise SystemExit(1)
