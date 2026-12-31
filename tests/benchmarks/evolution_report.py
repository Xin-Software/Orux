"""Validate paired probes, reconstruct every snapshot and measure the current document graph."""
from collections import Counter, deque
from itertools import product
import json
from statistics import median
import sys

from evolution_cases import CASES, CHECKPOINTS, SEEDS, scenario

MODELS = ("gpt-6-luna", "gpt-6-sol")
WORKERS = ("none", *MODELS)
POINTS = range(8,97,8)


def graph(current):
    nodes = set(current)
    adjacent = {k:set() for k in nodes}
    kinds, citations, titles, payloads = Counter(), set(), [], []
    missing = 0
    for key, doc in current.items():
        payload = doc["payload"]
        title = payload.get("title") or payload.get("scope")
        if title:
            titles.append(" ".join(title.lower().split()))
        payloads.append(json.dumps(payload,sort_keys=True))
        citations.update(doc["sources"])
        for link in doc["links"]:
            if link["id"] in nodes:
                kinds[link["kind"]] += 1
                adjacent[key].add(link["id"])
            else:
                missing += 1
    undirected = {k:v.copy() for k,v in adjacent.items()}
    for src, dsts in adjacent.items():
        for dst in dsts:
            undirected[dst].add(src)

    def reach(start, edges):
        depth = {start:0}
        queue = deque([start])
        while queue:
            key = queue.popleft()
            for target in edges[key]:
                if target not in depth:
                    depth[target] = depth[key]+1
                    queue.append(target)
        return depth

    remaining = nodes.copy()
    sizes = []
    while remaining:
        component = reach(next(iter(remaining)), undirected)
        sizes.append(len(component))
        remaining.difference_update(component)
    depth = max((max(reach(v,adjacent).values()) for v in nodes),default=0)
    return dict(documents=len(nodes), edges=sum(kinds.values()), kinds=dict(kinds),
                components=len(sizes), largest=max(sizes,default=0), isolated=sizes.count(1),
                depth=depth, missing=missing, coverage=len(citations),
                repeatedTitles=len(titles)-len(set(titles)), duplicatePayloads=len(nodes)-len(set(payloads)))


def validate(rows, lineage=False):
    points = range(8,129,8) if lineage else POINTS
    checkpoints = (64,128) if lineage else CHECKPOINTS
    policies = ["lineage","direct","preview"] if lineage else ["independent","linked"]
    expected = set()
    snapshots, memories, copies = {}, {}, {}
    for worker, seed in product(WORKERS, SEEDS):
        for point in points:
            if lineage and point%32 == 0:
                for offset in (4,2):
                    expected.add((worker,seed,point,"practice",f"train-{point-offset}"))
            expected.add((worker,seed,point,"snapshot"))
            if worker != "none":
                expected.add((worker,seed,point,"window"))
        arms = ["experience"] if worker=="none" else policies
        for point, arm, model, case in product(checkpoints, arms, MODELS, CASES):
            expected.add((worker,seed,point,"trial",arm,model,case))
    for r in rows:
        worker, seed, point, kind = (r[k] for k in ("worker","seed","point","kind"))
        key = (worker,seed,point,kind)
        if kind == "memory":
            identity = (worker,seed,r["id"],r["revision"])
            if identity in memories or worker not in MODELS or seed not in SEEDS or point not in points:
                raise ValueError(identity)
            if not set(r["sources"]).issubset({f"train-{i}" for i in range(point)}):
                raise ValueError(f"Unrecognised citation {identity}")
            memories[identity] = r
            continue
        if kind == "practice":
            key += (r["event"],)
            if r["tokens"] <= 0 or r["model"] not in MODELS:
                raise ValueError("Invalid practice")
        if kind == "snapshot":
            snapshots[key[:3]] = r
        if kind == "window":
            if r["tokens"] <= 0 or r["view"]["events"] != [f"train-{i}" for i in range(point-8,point)]:
                raise ValueError(f"Invalid worker window {key}")
        if kind == "trial":
            key += (r["arm"],r["model"],r["case"])
            snapshot = copies.setdefault(key[:3] if lineage else key[:3]+(r["arm"],),r["snapshot"])
            answer = scenario(seed, lineage)[1][point][r["case"]][1]
            if (r["snapshot"] != snapshot or r["expected"] != answer or r["tokens"] <= 0
                    or r["correct"] != (answer == r["answer"]) or len(r["steps"]) != r["tools"].get("recall",0)):
                raise ValueError(f"Invalid answer trace {key}")
            if r["arm"] == "experience" and r["reads"]:
                raise ValueError("Unexpected learned records in experience control")
        if key not in expected:
            raise ValueError(f"Unexpected or duplicate row {key}")
        expected.remove(key)
    if expected:
        raise ValueError(f"Missing {len(expected)} rows")
    for r in rows:
        if r["kind"]=="trial" and r["digest"] != snapshots[r["worker"],r["seed"],r["point"]]["digest"]:
            raise ValueError("Archive mismatch")
    for (worker,seed,point), snapshot in snapshots.items():
        available = [r for r in memories.values() if r["worker"]==worker and r["seed"]==seed
                     and r["point"]<=point]
        current = {r["id"]:r for r in available if snapshot["current"].get(r["id"])==r["revision"]}
        if len(current)!=len(snapshot["current"]) or len(available)!=snapshot["versions"]:
            raise ValueError(f"Missing records at {worker}/{seed}/{point}")
        snapshot["graph"] = graph(current)


def results(rows):
    validate(rows)
    for worker in WORKERS:
        group = [r for r in rows if r["worker"]==worker]
        for point in CHECKPOINTS:
            snaps = [r for r in group if r["kind"]=="snapshot" and r["point"]==point]
            for snap in snaps:
                yield dict(worker=worker,point=point,seed=snap["seed"],versions=snap["versions"],**snap["graph"])
        for model in MODELS:
            answers = [r for r in group if r.get("model")==model]
            arms = {}
            for arm in sorted({r["arm"] for r in answers}):
                data = sorted((r for r in answers if r["arm"]==arm),key=lambda r:(r["seed"],r["point"],r["case"]))
                arms[arm] = data
                yield dict(worker=worker,model=model,arm=arm,n=len(data),
                           correct=sum(r["correct"] for r in data),
                           byPoint=[sum(r["correct"] for r in data if r["point"]==p) for p in CHECKPOINTS],
                           bySeed=[sum(r["correct"] for r in data if r["seed"]==s) for s in SEEDS],
                           byCase={k:sum(r["correct"] for r in data if r["case"]==k) for k in CASES},
                           tokens=sum(r["tokens"] for r in data),latency=median(r["seconds"] for r in data),
                           exposed=sum(bool(r["exposed"].get("links")) for r in data),
                           steps=dict(Counter(s for r in data for s in r["steps"])))
            if worker!="none":
                diff=[b["correct"]-a["correct"] for a,b in zip(arms["independent"],arms["linked"],strict=True)]
                yield dict(worker=worker,model=model,wins=diff.count(1),losses=diff.count(-1))


if __name__ == "__main__":
    data=[]
    for path in sys.argv[1:]:
        with open(path) as stream:
            data.extend(json.loads(line) for line in stream if line.strip())
    for result in results(data):
        print(json.dumps(result))
