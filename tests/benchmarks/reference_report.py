"""Validate worker snapshots and score matched Host trials. No model calls."""
from collections import Counter
from itertools import product
import json
from statistics import median
import sys

MODELS = ("gpt-6-luna", "gpt-6-sol")
WORKERS = (*MODELS, "fixture")
POLICIES = ("pointers", "descriptive")
SEEDS = (501, 502, 503)
CASES = (24, 25, 27, 28, 29, 30, 31, 32, 35, 39, 40, 41)


def validate(rows):
    expected = set()
    snapshots = {}
    for worker, seed in product(WORKERS, SEEDS):
        expected.add((worker, seed, None, None, None, None))
        sizes, cases = ((8,), range(4)) if worker == "fixture" else ((288, 9000), CASES)
        for model, policy, size, case in product(MODELS, POLICIES, sizes, cases):
            expected.add((worker, seed, model, policy, size, case))
    for r in rows:
        key = tuple(r.get(k) for k in ("worker","seed","model","policy","size","case"))
        if r.get("kind") == "learning":
            key = (*key[:2], None, None, None, None)
            inv = r["inventory"]
            if inv["turns"] != (8 if r["worker"] == "fixture" else 48):
                raise ValueError(f"Wrong training length {key}")
            if r["worker"] != "fixture" and r["metrics"]["tokens"] <= 0:
                raise ValueError(f"Missing worker usage {key}")
        else:
            snapshot = snapshots.setdefault((r["worker"],r["seed"],r["size"]), r["snapshot"])
            if len(snapshot) != 64 or r["snapshot"] != snapshot:
                raise ValueError(f"Different archive for {key}")
            if len(r["steps"]) != r["tools"].get("recall", 0) or r["tokens"] <= 0:
                raise ValueError(f"Bad trace {key}")
        if key not in expected:
            raise ValueError(f"Unexpected or duplicate {key}")
        expected.remove(key)
    if expected:
        raise ValueError(f"Missing {len(expected)} rows")


def results(rows):
    validate(rows)
    for worker, model in product(WORKERS, MODELS):
        group = [r for r in rows if r["worker"] == worker and r.get("model") == model]
        arms = {}
        for policy in POLICIES:
            data = sorted((r for r in group if r["policy"] == policy),
                          key=lambda r:(r["seed"],r["size"],r["case"]))
            arms[policy] = data
            steps = Counter(s for r in data for s in r["steps"])
            yield dict(worker=worker, model=model, policy=policy, n=len(data),
                       correct=sum(r["correct"] for r in data),
                       tokens=sum(r["tokens"] for r in data),
                       seconds=median(r["seconds"] for r in data),
                       steps=dict(steps), first=sum(bool(r["firstTarget"]) for r in data),
                       offered=sum(bool(r["exposed"].get("links")) for r in data),
                       followed=sum("links" in r["steps"] for r in data),
                       bySize={s:sum(r["correct"] for r in data if r["size"] == s)
                               for s in sorted({r["size"] for r in data})},
                       misses=dict(Counter(r["case"] for r in data if not r["correct"])))
        changes = [b["correct"]-a["correct"] for a,b in zip(*arms.values(), strict=True)]
        yield dict(worker=worker, model=model, wins=changes.count(1), losses=changes.count(-1))


if __name__ == "__main__":
    rows = []
    for path in sys.argv[1:]:
        with open(path) as stream:
            rows.extend(json.loads(line) for line in stream if line.strip())
    for entry in results(rows):
        print(json.dumps(entry))
