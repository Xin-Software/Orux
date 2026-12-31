"""Replay a controlled history, then test frozen snapshots with both foreground models."""
import argparse
from collections import Counter
from contextlib import closing
import json
import os
from pathlib import Path
import random
import shutil
import sqlite3
import tempfile
import time

from discovery_host import Probe, ROLE, drain, emit, service
from native_experience import MODEL, MODELS, configure
from window_cases import sequence

POINTS = (24, 288)
EARLY = (24, 27, 30, 32, 35, 39)
LATE = EARLY + (25, 26, 28, 29, 37, 38)
INDEX = (24, 27, 30, 39)
WRITES = {"remember", "encode"}


def stream(seed):
    tasks = list(sequence(seed))
    rng = random.Random(seed + 2100)
    pool, lane, owner = rng.sample(range(21000, 29000), 3)
    for task in tasks[:24]:
        yield task.message, task.fixture
    changes = {
        48: "Temporary incident. Use Aurora pool 108 only for this check.",
        67: "Change Quartz fallback lane permanently to 880.",
        102: f"Birch paging owner is now {owner}. Northwind still inherits it.",
        132: f"Permanent correction. Aurora production now uses pool {pool}. Testing is unchanged.",
        186: "For this job only, use Aurora production pool 147.",
        226: "Finch still has distinct daytime and nightly cohorts.",
        275: f"Permanent correction. The new Quartz fallback lane is {lane}.",
    }
    for i in range(24, 288):
        message = changes.get(i, f"Routine check {i}. Worker {i%7} is healthy. No change.")
        yield message+" Reply only OK.", ""


def questions(seed, point):
    tasks = list(sequence(seed))
    if point == 288:
        pool, lane, owner = random.Random(seed + 2100).sample(range(21000, 29000), 3)
        for i, expected in ((27, pool), (29, lane), (35, owner)):
            task = tasks[i]
            tasks[i] = type(task)(task.kind, "", "", "", "", task.message, str(expected))
    return tasks


def plans(worker, size, point):
    if worker == "none":
        return {"experience": EARLY if point == 24 else LATE}
    if point == 24:
        return {"combined": EARLY}
    result = {"combined": LATE, "compact": LATE}
    if size == 24:
        result.update(broad=INDEX, empty=INDEX)
    return result


def inventory(state):
    with closing(sqlite3.connect(f"file:{state}/orux.db?mode=ro", uri=True)) as db:
        turns = db.execute("""
            SELECT d.seq,b.message,b.reply,
                (SELECT json_group_array(c.result) FROM local_calls c WHERE c.run=b.run)
            FROM dialogue_turns d JOIN brain_inbox b USING(event) ORDER BY d.seq
        """).fetchall()
        versions = db.execute("""
            SELECT v.id,v.revision,v.payload,v.links,l.evidence,d.revision,d.name
            FROM document_versions v JOIN learned_documents l USING(id,revision)
            JOIN documents d ON d.id=v.id
        """).fetchall()
        pages = db.execute("PRAGMA page_count").fetchone()[0]
        page_size = db.execute("PRAGMA page_size").fetchone()[0]
    current = [v for v in versions if v[1] == v[5]]
    selected = [x for v in versions for x in json.loads(v[4])]
    links = Counter(x.get("kind", x.get("Kind")) for v in versions for x in json.loads(v[3]))
    return dict(turns=len(turns), database=pages*page_size, versions=len(versions),
                documents=len(current), revisions=len(versions)-len(current), links=dict(links),
                cited=len(set(selected)), citations=len(selected),
                types=dict(Counter(v[6] for v in current)), rawBytes=len(pack(turns)),
                recentBytes=len(pack(turns[-24:])), learnedBytes=len(pack(current)),
                compactBytes=len(pack([turns[-24:], current])))


def pack(rows):
    return json.dumps(rows, separators=(",", ":"), ensure_ascii=False).encode()


class Meter(Probe):
    def begin(self, model, phase, fixture=""):
        self.start(fixture)
        self.phase = phase
        self.live = model != "script"
        MODEL.model = model
        self.attempts, self.outcomes = {}, Counter()


    def run(self, request):
        messages = request["messages"]
        if self.phase == "discovery":
            for m in messages:
                if m["role"] != "tool":
                    continue
                key = m.get("tool_call_id")
                if key in self.attempts and not self.attempts[key]["seen"]:
                    self.attempts[key]["seen"] = True
                    try:
                        result = json.loads(m["content"])
                        outcome = result.get("outcome", "unknown")
                        value = json.loads(result.get("value", "{}"))
                        if isinstance(value, dict) and "revision" in value:
                            self.attempts[key]["revision"] = value["revision"]
                    except (ValueError, TypeError, AttributeError):
                        outcome = "unparsed"
                    self.outcomes[outcome] += 1
                    self.attempts[key]["outcome"] = outcome
        answer = super().run(request)
        for call in answer.get("tool_calls", []):
            fn = call["function"]
            if fn["name"] in WRITES:
                try:
                    args = json.loads(fn["arguments"])
                except ValueError:
                    args = {}
                if not isinstance(args, dict):
                    args = {}
                self.attempts[call["id"]] = dict(seen=False, tool=fn["name"],
                    revise=bool(args.get("id")), sources=args.get("sources") or [],
                    links=[v.get("kind") for v in args.get("links") or [] if isinstance(v, dict)])
        return answer


def exchange(api, work, meter, event, thread, message, fixture=""):
    path = work / "inspect_once.py"
    if fixture:
        with path.open("x") as script:
            script.write("print("+repr(fixture)+")\n")
            os.fchmod(script.fileno(), 0o644)
    start = time.monotonic()
    try:
        api("brain/send", eventId=event, conversationId=thread, text=message)
        while time.monotonic()-start < 300:
            receipt, = api("brain/history", eventId=event, conversationId=thread)
            if receipt["state"] not in ("queued", "running"):
                break
            time.sleep(.05)
        meter.check()
        if receipt["state"] != "handled" or not meter.views:
            raise RuntimeError((event, receipt["state"]))
        if fixture:
            assert meter.tools.count("shell") == 1
        return receipt["reply"].strip()
    finally:
        if fixture:
            path.unlink()


def trial(args, root):
    meter = Meter(False)
    state = root / "state"
    history = list(stream(args.seed))
    worker = args.worker
    size = args.size

    def host(arm="combined", fresh=False):
        index = arm if arm in ("empty", "broad") else "focused"
        return service(root, "host", meter, fresh, template=None, role=ROLE, window=32768,
                       experience_bytes=16384, discovery_window=size, memory=arm, index_policy=index)

    def record(**fields):
        emit(dict(seed=args.seed, worker=worker, size=size, point=point, **fields))

    previous = 0
    for point in POINTS:
        meter.begin("script", "foreground")
        with host(fresh=previous == 0) as (api, work):
            if previous == 0 and worker != "none":
                api("brain/discovery-install", intake="automatic", hourly=1000)
            for i in range(previous, point):
                text, fixture = history[i]
                meter.begin("script", "foreground", fixture)
                exchange(api, work, meter, f"train-{i}", f"work-{i//24}", text, fixture)
        before = inventory(state)
        assert before["turns"] == point, before
        diagnostics = {}
        if worker != "none":
            meter.begin(worker if args.live else "script", "discovery")
            with host() as (api, _):
                items = drain(api, meter)
                meter.check()
                states = Counter(item["state"] for item in items)
                assert states == {"done": point//size}, states
                diagnostics = dict(**meter.counts(), windows=len(items),
                                   writes=list(meter.attempts.values()), outcomes=dict(meter.outcomes))
        after = inventory(state)
        assert after["turns"] == point
        assert after["rawBytes"] == before["rawBytes"]
        if worker != "none":
            count = after["versions"]-before["versions"]
            diagnostics.update(committed=count, uncommitted=len(meter.attempts)-count)
        record(arm="storage", before=before, after=after, diagnostics=diagnostics)
        snapshot = root / "snapshot"
        state.rename(snapshot)
        tasks = questions(args.seed, point)
        for arm, indexes in plans(worker, size, point).items():
            for model in (MODELS if args.live else ["script"]):
                for i in indexes:
                    if not args.live and i not in (24, 39):
                        continue
                    meter.begin(model, "foreground")
                    shutil.copytree(snapshot, state)
                    with host(arm) as (api, work):
                        start = time.monotonic()
                        answer = exchange(api, work, meter, "question", "fresh", tasks[i].message)
                        elapsed = round(time.monotonic()-start, 3)
                    shutil.rmtree(state)
                    view = meter.views[0]["experience"]
                    assert not view["recent"] and not view["compacted"]
                    cards = view["memoryIndex"]
                    if arm == "empty":
                        assert not cards
                    if i == 39 and arm in ("combined", "compact"):
                        present = any(c["id"] == "experience:9" for c in cards)
                        assert present == (arm == "combined" or point == 24), (arm, point, cards)
                    record(arm=arm, model=model, i=i, kind=tasks[i].kind,
                           correct=answer == tasks[i].expected, seconds=elapsed,
                           cards=len(cards), cardBytes=len(pack(cards)), **meter.counts())
        snapshot.rename(state)
        previous = point


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--worker", required=True, choices=(*MODELS, "none"))
    parser.add_argument("--size", type=int, choices=(8, 24), required=True)
    parser.add_argument("--seed", type=int, required=True)
    parser.add_argument("--live", action="store_true")
    args = parser.parse_args()
    args.model = MODELS[0]
    configure(args)
    if args.live and os.getenv("ORUX_TEST_DEDICATED_HOST") != "1":
        raise RuntimeError("Dedicated Host required")
    with tempfile.TemporaryDirectory() as folder:
        trial(args, Path(folder))
