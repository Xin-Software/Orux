"""Validate the complete scale matrix and aggregate each shared snapshot once."""
from itertools import product
import json
from statistics import mean
import sys

MODELS = ("gpt-6-luna", "gpt-6-sol")
SEEDS = (501, 502, 503)
WORKERS = [("none", 24), *product(MODELS, (8, 24))]
EARLY = (24, 27, 30, 32, 35, 39)
LATE = EARLY + (25, 26, 28, 29, 37, 38)
INDEX = (24, 27, 30, 39)


def matrix():
    for seed, (worker, size), point in product(SEEDS, WORKERS, (24, 288)):
        prefix = seed, worker, size, point
        yield (*prefix, "storage", None, None)
        for model in MODELS:
            for i in EARLY if point == 24 else LATE:
                arm = "experience" if worker == "none" else "combined"
                yield (*prefix, arm, model, i)
                if point == 288 and worker != "none":
                    yield (*prefix, "compact", model, i)
                    if size == 24 and i in INDEX:
                        for policy in ("broad", "empty"):
                            yield (*prefix, policy, model, i)


def validate(rows):
    expected = set(matrix())
    for r in rows:
        key = tuple(r.get(x) for x in ("seed","worker","size","point","arm","model","i"))
        if key not in expected:
            raise ValueError(f"Unexpected or duplicate row {key}")
        expected.remove(key)
        if r["arm"] == "storage":
            if r["after"]["turns"] != r["point"]:
                raise ValueError(f"Bad history {key}")
            if r["worker"] == "none":
                if r["after"]["versions"] or r["diagnostics"]:
                    raise ValueError(f"Baseline leak {key}")
                continue
            d = r["diagnostics"]
            if d["windows"] * r["size"] != r["point"]:
                raise ValueError(f"Missing windows {key}")
            if d["committed"] != r["after"]["versions"] - r["before"]["versions"]:
                raise ValueError(f"Bad write count {key}")
        else:
            d = r
            if r["arm"] == "empty" and r["cards"]:
                raise ValueError(f"Unexpected index {key}")
        if d["calls"] < 1 or d["tokens"] < 1:
            raise ValueError(f"Missing model usage {key}")
    if expected:
        raise ValueError(f"Missing {len(expected)} rows")


def aggregate(data):
    return dict(n=len(data), score=sum(r["correct"] for r in data),
                calls=sum(r["calls"] for r in data), tokens=sum(r["tokens"] for r in data),
                recall=sum(r["tools"].get("recall",0) for r in data),
                bytes=sum(r["cardBytes"] for r in data),
                empty=sum(not r["cards"] for r in data))


def write_counts(stages, size):
    attempts = [w for stage in stages for w in stage.get("writes", [])]
    spans = []
    for write in attempts:
        sources = write["sources"]
        if all(s.startswith("train-") and s[6:].isdigit() and int(s[6:]) < 288 for s in sources):
            if len({int(s[6:])//size for s in sources}) > 1:
                spans.append(write)
    return dict(attempts=len(attempts), revisionsRequested=sum(w["revise"] for w in attempts),
                returnedVersions=sum("revision" in w for w in attempts),
                crossWindow=len(spans), crossWindowVersions=sum("revision" in w for w in spans))


def summary(rows):
    validate(rows)
    for worker, size in WORKERS:
        subset = [r for r in rows if (r["worker"],r["size"]) == (worker,size)]
        learned = [r for r in subset if r["arm"] == "storage"]
        for point in (24,288):
            stores = [r["after"] for r in learned if r["point"] == point]
            stages = [r["diagnostics"] for r in learned if r["point"] <= point]
            totals = {k: sum(d.get(k,0) for d in stages) for k in
                      ("tokens", "calls", "committed", "uncommitted")}
            space = {k: round(mean(s[k] for s in stores)) for k in
                     ("database","rawBytes","recentBytes","learnedBytes","compactBytes")}
            yield dict(worker=worker, size=size, point=point, arm="storage", **space, **totals,
                       **write_counts(stages, size))
            for model in MODELS:
                tested = [r for r in subset if r.get("model") == model and r["point"] == point]
                for arm in sorted(set(r["arm"] for r in tested)):
                    data = [r for r in tested if r["arm"] == arm]
                    if size == 24 and point == 288 and arm == "combined":
                        yield dict(worker=worker, size=size, point=point, arm="focused-subset",
                                   model=model, **aggregate([r for r in data if r["i"] in INDEX]))
                    yield dict(worker=worker, size=size, point=point, arm=arm, model=model,
                               common=sum(r["correct"] for r in data if r["i"] in EARLY),
                               **aggregate(data))


if __name__ == "__main__":
    rows = []
    for path in sys.argv[1:]:
        with open(path) as stream:
            rows.extend(json.loads(line) for line in stream if line.strip())
    for result in summary(rows):
        print(json.dumps(result))
