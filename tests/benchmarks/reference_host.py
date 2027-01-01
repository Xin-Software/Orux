"""Compare reference labels on byte-identical Host snapshots, including a controlled link task."""
import argparse
from collections import Counter
from hashlib import sha256
import json
import os
from pathlib import Path
import random
import shutil
import tempfile
import time

from progressive_host import NavigationTrace, expand
from retrieval_host import (MODELS, ROLE, configure, drain, emit, exchange, inventory,
                            pad, service, trial)
from callable_brain import call

POLICIES = ("pointers", "descriptive")
TEAMS = ("Cedar", "Birch", "Juniper", "Maple")
PROJECTS = ("Zinc", "Brass", "Copper", "Nickel")


class References(NavigationTrace):
    def begin(self, model, phase, fixture=""):
        super().begin(model, phase, fixture)
        self.addresses = {}
        self.steps = []
        self.exposed = Counter()

    def observe(self, data):
        def remember(links, group):
            for link in links or []:
                if link.get("id"):
                    self.addresses[link["id"]] = group
                    self.exposed[group] += 1
        for doc in data.get("documents") or []:
            for group in ("links", "sources", "revisions"):
                remember(doc.get(group), group)
        rows = data.get("experience") or []
        for row in rows if isinstance(rows, list) else [rows]:
            if not isinstance(row, dict):
                continue
            remember(row.get("neighbours"), "neighbours")
            for group in ("links", "sources", "revisions"):
                remember(row.get("index", {}).get(group), group)

    def run(self, request):
        if self.phase == "foreground":
            for m in request["messages"]:
                if m["role"] != "tool" or m.get("tool_call_id") in self.observed:
                    continue
                try:
                    data = json.loads(json.loads(m["content"])["value"])
                except (KeyError, TypeError, ValueError):
                    continue
                if isinstance(data, dict):
                    self.observe(data)
        answer = super().run(request)
        if self.phase == "foreground":
            for call_data in answer.get("tool_calls", []):
                fn = call_data["function"]
                if fn["name"] != "recall":
                    continue
                try:
                    q = str(json.loads(fn["arguments"]).get("query", "")).strip()
                except (ValueError, AttributeError, TypeError):
                    q = ""
                target = q.removeprefix("open:")
                self.steps.append((self.addresses.get(target, "other"), target))
        return answer


class Directory(References):
    """Build a fixed four-child graph through real Discovery writes."""
    def __init__(self, seed):
        super().__init__(False)
        self.codes = random.Random(seed).sample(range(10000, 90000), len(TEAMS))
        self.ids = []
        self.assignment = random.Random(seed+1783).sample(range(4), 4)
        self.link_order = random.Random(seed+911).sample(range(4), 4)
        self.directory = " ".join(f"{p} uses {TEAMS[i]}." for p,i in zip(PROJECTS, self.assignment))

    def run(self, request):
        if self.phase != "discovery":
            return super().run(request)
        tools = [m for m in request["messages"] if m["role"] == "tool"]
        if tools:
            value = json.loads(json.loads(tools[-1]["content"])["value"])
            assert value.get("persisted"), value
            self.ids.append(value["id"])
        i = len(self.ids)
        if i == 5:
            return dict(role="assistant", content="Done")
        if i < 4:
            payload = dict(title=TEAMS[i], description="Team release record",
                           content=f"Release number {self.codes[i]}")
            links = []
        else:
            payload = dict(title="Assignments", description="Project directory",
                           content=self.directory)
            links = [dict(kind="supports", id=self.ids[index]) for index in self.link_order]
        answer = call("encode", name="orux.overview", version=1, payload=payload,
                      links=links, sources=[f"train-{i}"])
        answer["tool_calls"][0]["id"] += str(i)
        return answer


def fingerprint(state):
    return sha256((state / "orux.db").read_bytes()).hexdigest()


def compare(args, root, meter, host, tasks, cases):
    snapshot, state = root / "snapshot", root / "state"
    fixture = args.worker == "fixture"
    for size in (8,) if fixture else (288, 9000):
        if not fixture:
            pad(snapshot, size)
        digest = fingerprint(snapshot)
        for model in MODELS if args.live else ["script"]:
            for i in cases if args.live else (0,):
                order = args.seed + i + MODELS.index(model) if args.live else 0
                policies = POLICIES if order % 2 else POLICIES[::-1]
                for policy in policies:
                    shutil.copytree(snapshot, state)
                    assert fingerprint(state) == digest
                    meter.begin(model, "foreground")
                    if fixture:
                        message = (f"Open directory {meter.ids[-1]} with recall. Follow the linked "
                                   f"team record for {PROJECTS[i]}. What is its release number? "
                                   "Reply only with the number or UNKNOWN.")
                        expected = str(meter.codes[meter.assignment[i]])
                        if not args.live:
                            meter.query = "open:"+meter.ids[-1]
                    else:
                        message, expected = tasks[i].message, tasks[i].expected
                    with host(presentation=policy) as (api, work):
                        meter.started = time.monotonic()
                        reply = exchange(api, work, meter, "ask", "fresh", message)
                        elapsed = round(time.monotonic()-meter.started, 3)
                    shutil.rmtree(state)
                    assert not meter.views[0]["experience"]["recent"]
                    if fixture and args.live:
                        assert expected not in json.dumps(meter.views[0]["experience"]["memoryIndex"])
                    edges = [key for group,key in meter.steps if group=="links"]
                    if not args.live:
                        assert meter.exposed["links"] == 4, meter.exposed
                    emit(dict(seed=args.seed, worker=args.worker, policy=policy, size=size,
                              snapshot=digest, model=model, case=i, correct=reply==expected,
                              seconds=elapsed, exposed=dict(meter.exposed),
                              steps=[g for g,_ in meter.steps],
                              firstTarget=bool(edges and edges[0]==meter.ids[meter.assignment[i]]) if fixture else None,
                              **meter.counts()))


def graph(args, root):
    meter = Directory(args.seed)
    def host(fresh=False, presentation="descriptive"):
        return service(root, "host", meter, fresh, template=None, role=ROLE, window=32768,
                       experience_bytes=16384, discovery_window=8, memory="combined",
                       index_policy=presentation)
    meter.begin("script", "foreground")
    with host(True) as (api, work):
        api("brain/discovery-install", intake="automatic", hourly=500)
        messages = [f"{t} serial {c}" for t,c in zip(TEAMS,meter.codes)]
        messages.append(meter.directory)
        for i,message in enumerate(messages+["Ready"]*3):
            meter.begin("script", "foreground")
            exchange(api, work, meter, f"train-{i}", "training", message)
    meter.begin("script", "discovery")
    with host() as (api, _):
        items = drain(api, meter)
        meter.check()
        assert [q["state"] for q in items] == ["done"], items
    state = root / "state"
    saved = inventory(state)
    assert saved["documents"] == 5 and saved["links"]["supports"] == 4, saved
    emit(dict(seed=args.seed, worker=args.worker, kind="learning", inventory=saved,
              assignment=meter.assignment, linkOrder=meter.link_order))
    state.rename(root / "snapshot")
    compare(args, root, meter, host, [], range(4))


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--worker", required=True, choices=(*MODELS, "fixture"))
    parser.add_argument("--seed", type=int, required=True)
    parser.add_argument("--live", action="store_true")
    args = parser.parse_args()
    args.model, args.policy = MODELS[0], "descriptive"
    configure(args)
    if args.live and os.getenv("ORUX_TEST_DEDICATED_HOST") != "1":
        raise RuntimeError("Dedicated Host required")
    with tempfile.TemporaryDirectory() as folder:
        if args.worker == "fixture":
            graph(args, Path(folder))
        else:
            assert args.live
            trial(args, Path(folder), trace=References, expand=expand, evaluate=compare)
