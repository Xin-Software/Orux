"""Compare three memory policies from one closed Host state per model and seed."""
import argparse
from collections import Counter
import json
import os
from pathlib import Path
import shutil
import tempfile
import time

from episode_host import ROLE
from native_experience import Native
from runner import MODELS, configure, emit, response, service
from window_cases import sequence
from delayed_learning import drain


class Probe(Native):
    def run(self, request):
        allowed = {"read_memory", "search_memory", "memory_tree", "shell"}
        if self.phase == "discovery":
            allowed = {"recall", "encode"}
            if len(self.usage) >= 120:
                raise RuntimeError("Discovery inference limit")
            if not self.live:
                self.usage.append({})
                return dict(role="assistant", content="Done")
        filtered = [t for t in request.get("tools", []) if t["function"]["name"] in allowed]
        return super().run(dict(request, tools=filtered))

    def counts(self):
        self.check()
        return dict(calls=len(self.usage), tokens=sum(u.get("total_tokens", 0) for u in self.usage),
                    tools=dict(Counter(self.tools)))


def trial(args, root):
    tasks = list(sequence(args.seed))
    assert [t.kind for t in tasks[:24]] == ["setup"] * 24 and len(tasks) == 40
    probe = Probe(args.live)

    def host(arm, fresh=False):
        return service(root, "host", probe, fresh, template=None, role=ROLE, window=32768,
                       experience_bytes=16384, discovery_window=4, memory=arm)

    def record(arm, i, **fields):
        emit(dict(model=args.model, seed=args.seed, arm=arm, i=i, **probe.counts(), **fields))

    def send(api, work, arm, i):
        task = tasks[i]
        probe.start(task.fixture)
        path = work / "inspect_once.py"
        if task.fixture:
            with path.open("x") as script:
                script.write("print("+repr(task.fixture)+")\n")
                os.fchmod(script.fileno(), 0o644)
        start = time.monotonic()
        try:
            receipt = response(api, task.thread or f"test-{i}", f"case-{i}", task.message)
        finally:
            if task.fixture:
                path.unlink()
        probe.check()
        if receipt["state"] != "handled" or not probe.views:
            raise RuntimeError((i, receipt["state"]))
        history = probe.views[0]["experience"]
        cards = history["memoryIndex"]
        if i >= 24:
            assert not history["recent"] and not history["compacted"]
            if arm == "knowledge":
                assert not any(c["id"].startswith("experience:") for c in cards)
        if task.fixture:
            assert probe.tools.count("shell") == 1
        record(arm, i, kind=task.kind, correct=receipt["reply"].strip() == task.expected,
               seconds=round(time.monotonic()-start, 3), compacted=bool(history["compacted"]),
               knowledge=sum("type" in c for c in cards), experience=sum("type" not in c for c in cards))

    with host("combined", True) as (api, work):
        api("brain/discovery-install", intake="automatic", hourly=500)
        for i in range(24):
            send(api, work, "train", i)
        queue = api("brain/discovery")["items"]
        assert len(queue) == 6, [(r["state"], r["reason"]) for r in queue]

    def evaluate(arm):
        snapshot = root / "saved"
        state.rename(snapshot)
        for i in range(24, 40):
            shutil.copytree(snapshot, state)
            with host(arm) as (api, work):
                assert api("brain/discovery")["paused"]
                send(api, work, arm, i)
            shutil.rmtree(state)
        snapshot.rename(state)

    # Copy only closed, temporary installations. Restore to the same absolute state path.
    state = root / "state"
    for arm in ("experience", "knowledge"):
        if arm == "knowledge":
            with host("combined") as (api, _):
                probe.start("")
                start = time.monotonic()
                items = drain(api, probe)
                probe.check()
                states = Counter(item["state"] for item in items)
                docs = {}
                for term in ("Aurora Birch Delta Orion Garnet Quartz Northwind Merlin Orchid "
                             "Marsh Finch Mercury").split():
                    for doc in api("document/search", query=term)["items"]:
                        docs[doc["id"]] = doc
                record("discovery", -1, kind="cost", states=dict(states), documents=len(docs),
                       revised=sum(d["revision"] > 1 for d in docs.values()),
                       cited=sum(bool(d.get("evidenceEvents")) for d in docs.values()),
                       seconds=round(time.monotonic()-start, 3))
                assert len(items) == 6 and states["done"] == 6, states
        evaluate(arm)
    evaluate("combined")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--model", choices=MODELS, required=True)
    parser.add_argument("--seed", type=int, required=True)
    parser.add_argument("--live", action="store_true")
    args = parser.parse_args()
    configure(args)
    if args.live and os.getenv("ORUX_TEST_DEDICATED_HOST") != "1":
        raise RuntimeError("Dedicated Host required")
    with tempfile.TemporaryDirectory() as folder:
        trial(args, Path(folder))
