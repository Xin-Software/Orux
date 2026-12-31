"""Measure access to a fixed history as a controlled archive of similar reports grows."""
import argparse
from collections import Counter
from contextlib import closing
import json
import os
from pathlib import Path
import re
import shutil
import sqlite3
import tempfile
import time

from scale_host import (MODELS, Meter, ROLE, configure, drain, emit, exchange, inventory,
                        pack, questions, service, stream)

SIZES = (288, 1000, 3000, 9000)
CASES = (24, 27, 28, 29, 30, 32, 35, 39)
PROJECTS = ("Aurora", "Finch", "Orion", "Merlin", "Garnet", "Quartz", "Birch", "Marsh")
TOPICS = ("production pool", "testing pool", "probe build", "deployment id",
          "slot allocation", "fallback lane", "paging owner", "worker status")


def pad(state, total):
    """Insert synthetic search fixtures only in a closed, disposable evaluation copy."""
    with closing(sqlite3.connect(state / "orux.db")) as db, db:
        db.execute("PRAGMA foreign_keys=ON")
        old, = db.execute("SELECT count(*) FROM dialogue_turns").fetchone()
        assert 48 <= old < total
        # Offset project and topic cycles. These are closed drills, never policy changes.
        items = [(f"drill-{i}", f"archive-{i//32}",
                  f"Closed drill {i}. {PROJECTS[i%8]} {TOPICS[(i//8)%8]} simulation only. "
                  "No configuration change.") for i in range(old, total)]
        db.executemany("""
            INSERT INTO runs(id,owner,key,fingerprint,workflow,version,prompt,state,created,updated)
            SELECT ?,owner,?,fingerprint,workflow,version,'{}','completed',created,updated
            FROM runs WHERE id=(SELECT run FROM brain_inbox WHERE event='train-0')
        """, [(key, key) for key, _, _ in items])
        db.executemany("""
            INSERT INTO brain_inbox(event,thread,message,remember,created,state,run,reply)
            VALUES(?,?,?,0,CURRENT_TIMESTAMP,'handled',?,'OK')
        """, [(key, thread, msg, key) for key, thread, msg in items])
        db.executemany("INSERT INTO dialogue_turns(event,thread) VALUES(?,?)",
                       [(key, thread) for key, thread, _ in items])
        assert db.execute("SELECT count(*) FROM dialogue_turns").fetchone()[0] == total
        assert not db.execute("PRAGMA foreign_key_check").fetchone()


class Trace(Meter):
    def begin(self, model, phase, fixture=""):
        super().begin(model, phase, fixture)
        self.observed = {}
        self.retrieved = []
        self.started = time.monotonic()
        self.first = None

    def run(self, request):
        for m in request["messages"]:
            if m["role"] != "tool":
                continue
            key = m.get("tool_call_id")
            if key in self.observed:
                continue
            try:
                payload = json.loads(json.loads(m["content"])["value"])
            except (KeyError, ValueError, TypeError):
                payload = {}
            if not isinstance(payload, dict):
                payload = {}
            self.observed[key] = (payload.get("persisted"), str(payload.get("error", ""))[:80])
            if self.phase == "foreground":
                self.retrieved.append((time.monotonic()-self.started, m["content"]))
        if self.first is None:
            self.first = time.monotonic()-self.started
        return super().run(request)

    def diagnostics(self, i, expected):
        cards = self.views[0]["experience"]["memoryIndex"]
        raw = [c for c in cards if c["id"].startswith("experience:")]
        drills = sum(int(c["id"].split(":")[1]) > 48 for c in raw)
        # For direct numeric facts only. Calculated answers and linked reasoning are separate.
        direct = i in (27, 28, 29, 30, 39)
        hit = re.compile(r"(?<!\d)"+re.escape(expected)+r"(?!\d)")
        visible = bool(hit.search(json.dumps(cards))) if direct else None
        results = [elapsed for elapsed, content in self.retrieved if hit.search(content)]
        elapsed = self.first if visible else next(iter(results), None)
        return dict(cards=len(cards), cardBytes=len(pack(cards)), drills=drills,
                    overview=len(cards)-len(raw), visible=visible,
                    firstHit=bool(hit.search(self.retrieved[0][1])) if direct and self.retrieved else None,
                    hitSeconds=round(elapsed, 3) if direct and elapsed is not None else None,
                    contextSeconds=round(self.first, 3))


def diagnose(state, size, i):
    print("scripted failure", size, i, flush=True)
    with closing(sqlite3.connect(f"file:{state}/orux.db?mode=ro", uri=True)) as db:
        for sql in (
            "select state, reason, run from brain_inbox where event='ask'",
            "select workflow,state,run_reason,substr(result,1,180) from runs order by rowid desc limit 5",
            "select block,status,result_case,duration from activity_occurrences order by rowid desc limit 8",
            "select state,finish from attempts order by rowid desc limit 4",
            "select substr(body,1,200) from operation_receipts order by rowid desc limit 3",
            "pragma page_count",
        ):
            print(db.execute(sql).fetchall())
    print((state/"service.log").read_text()[-1000:])


def trial(args, root, *, trace=Trace, expand=None, evaluate=None):
    meter = trace(False)
    state = root / "state"
    policy = args.policy
    index = "maintenance" if policy == "maintenance" else "focused"
    if policy in ("progressive", "navigation", "descriptive"):
        index = "descriptive" if policy == "descriptive" else "progressive"
    history = list(stream(args.seed))
    chosen = list(range(24)) + [48, 67, 102, 132, 186, 226, 275] + list(range(250, 267))
    assert len(chosen) == 48
    tasks = questions(args.seed, 288)

    cases = expand(tasks, history, args.seed) if expand else CASES

    def host(fresh=False, presentation=None):
        return service(root, "host", meter, fresh, template=None, role=ROLE, window=32768,
                       experience_bytes=16384, discovery_window=8, memory="combined",
                       index_policy=presentation or index)

    def record(**fields):
        emit(dict(seed=args.seed, policy=policy, worker=args.worker, **fields))

    meter.begin("script", "foreground")
    with host(True) as (api, work):
        if args.worker != "none":
            api("brain/discovery-install", intake="automatic", hourly=500)
        for i, original in enumerate(chosen):
            text, fixture = history[original]
            meter.begin("script", "foreground", fixture)
            exchange(api, work, meter, f"train-{i}", f"work-{i//8}", text, fixture)
    metrics = {}
    if args.worker != "none":
        meter.begin(args.worker if args.live else "script", "discovery")
        with host() as (api, _):
            items = drain(api, meter)
            meter.check()
            assert Counter(item["state"] for item in items) == {"done": 6}, items
        for key, write in meter.attempts.items():
            write["persisted"], write["error"] = meter.observed.get(key, (None, "unobserved"))
        metrics = dict(**meter.counts(), attempts=list(meter.attempts.values()))
    saved = inventory(state)
    assert saved["turns"] == 48
    record(kind="learning", inventory=saved, metrics=metrics)
    snapshot = root / "snapshot"
    state.rename(snapshot)
    if evaluate:
        return evaluate(args, root, meter, host, tasks, cases)
    for size in SIZES:
        if not args.live and size not in (288, 9000):
            continue
        pad(snapshot, size)
        for model in MODELS if args.live else ["script"]:
            for i in cases if args.live else (24, 39):
                shutil.copytree(snapshot, state)
                meter.begin(model, "foreground")
                with host() as (api, work):
                    task = tasks[i]
                    meter.started = time.monotonic()
                    try:
                        reply = exchange(api, work, meter, "ask", "fresh", task.message)
                    except RuntimeError:
                        if not args.live:
                            diagnose(state, size, i)
                        raise
                    seconds = round(time.monotonic()-meter.started, 3)
                shutil.rmtree(state)
                assert not meter.views[0]["experience"]["recent"]
                record(kind=task.kind, model=model, size=size, case=i, correct=reply==task.expected,
                       seconds=seconds, **meter.counts(), **meter.diagnostics(i,task.expected))


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--policy", required=True, choices=("experience","previous","maintenance"))
    parser.add_argument("--worker", required=True, choices=(*MODELS,"none"))
    parser.add_argument("--seed", type=int, required=True)
    parser.add_argument("--live", action="store_true")
    args = parser.parse_args()
    assert (args.policy == "experience") == (args.worker == "none")
    args.model = MODELS[0]
    configure(args)
    if args.live and os.getenv("ORUX_TEST_DEDICATED_HOST") != "1":
        raise RuntimeError("Dedicated Host required")
    with tempfile.TemporaryDirectory() as folder:
        trial(args, Path(folder))
