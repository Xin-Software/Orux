"""Check every matched case and summarise actual worker and foreground costs separately."""
from collections import Counter
from itertools import product
import json
from statistics import median
import sys

MODELS = ("gpt-6-luna", "gpt-6-sol")
ARMS = [("experience", "none"), *product(("previous", "maintenance"), MODELS)]
SEEDS = (501, 502, 503)
SIZES = (288, 1000, 3000, 9000)
QUESTIONS = {24:"control", 27:"revision", 28:"scope", 29:"revision",
             30:"tool", 32:"transfer", 35:"link", 39:"fact"}


def validate(rows, arms=ARMS, questions=QUESTIONS):
    expected = {}
    for (policy, worker), seed in product(arms, SEEDS):
        prefix = policy, worker, seed
        expected[*prefix, None, None, None] = "learning"
        for model, size, case in product(MODELS, SIZES, questions):
            expected[*prefix, model, size, case] = questions[case]
    for r in rows:
        key = tuple(r.get(k) for k in ("policy","worker","seed","model","size","case"))
        if expected.pop(key, None) != r["kind"]:
            raise ValueError(f"Missing label or unexpected case {key}")
        metrics = r
        if r["kind"] == "learning":
            metrics = r["metrics"]
            inv = r["inventory"]
            if inv["turns"] != 48 or inv["versions"] != inv["documents"] + inv["revisions"]:
                raise ValueError(f"Invalid settlement history {key}")
            if r["worker"] == "none":
                if metrics or inv["versions"]:
                    raise ValueError(f"Control has learned state {key}")
                continue
        elif r["cards"] > (6 if r["policy"] in ("maintenance", "navigation", "progressive") else 10):
            raise ValueError(f"Card limit exceeded {key}")
        if metrics["tokens"] <= 0 or metrics["calls"] < 1:
            raise ValueError(f"Missing usage {key}")
    if expected:
        raise ValueError(f"Missing {len(expected)} rows")


def foreground(data):
    visible = [r for r in data if r["visible"] is not None]
    first = [r for r in visible if r["firstHit"] is not None]
    found = [r["hitSeconds"] for r in visible if r["hitSeconds"] is not None]
    return dict(n=len(data), correct=sum(r["correct"] for r in data),
                scores=[sum(r["correct"] for r in data if r["seed"] == seed) for seed in SEEDS],
                misses=dict(Counter(r["case"] for r in data if not r["correct"])),
                calls=sum(r["calls"] for r in data), tokens=sum(r["tokens"] for r in data),
                recall=sum(r["tools"].get("recall",0) for r in data),
                bytes=sum(r["cardBytes"] for r in data), cards=sum(r["cards"] for r in data),
                drills=sum(r["drills"] for r in data), overview=sum(r["overview"] for r in data),
                visible=sum(r["visible"] for r in visible), direct=len(visible),
                firstHits=sum(r["firstHit"] for r in first), firstChecks=len(first),
                found=len(found), medianHit=median(found) if found else None,
                medianTime=median(r["seconds"] for r in data))


def learning(data):
    metrics = [r["metrics"] for r in data]
    inv = [r["inventory"] for r in data]
    writes = [w for m in metrics for w in m.get("attempts", [])]
    cross = [w for w in writes if len({int(e[6:])//8 for e in w["sources"]
                                      if e.startswith("train-") and e[6:].isdigit()}) > 1]
    rejected = [w for w in writes if w["error"] and w["sources"]]
    addresses = Counter(prefix for prefix in ("event:", "experience:")
                        for w in rejected if all(e.startswith(prefix) for e in w["sources"]))
    return dict(rejectedAddresses=dict(addresses), calls=sum(m.get("calls",0) for m in metrics),
                tokens=sum(m.get("tokens",0) for m in metrics),
                attempts=len(writes), revise=sum(w["revise"] for w in writes),
                committed=sum(i["versions"] for i in inv), revised=sum(i["revisions"] for i in inv),
                persisted=sum(w["persisted"] is True for w in writes),
                errors=dict(Counter(w["error"] for w in writes if w["error"])),
                cross=len(cross), crossReturns=sum("revision" in w for w in cross),
                crossPersisted=sum(w["persisted"] is True for w in cross),
                links=dict(sum((Counter(i["links"]) for i in inv), Counter())))


def summary(rows):
    validate(rows)
    for policy, worker in ARMS:
        group = [r for r in rows if (r["policy"],r["worker"]) == (policy,worker)]
        yield dict(policy=policy, worker=worker, **learning([r for r in group if r["kind"]=="learning"]))
        for model, size in product(MODELS, (*SIZES, None)):
            subset = [r for r in group if r.get("model")==model and (size is None or r["size"]==size)]
            yield dict(policy=policy, worker=worker, model=model, size=size, **foreground(subset))


if __name__ == "__main__":
    rows = []
    for path in sys.argv[1:]:
        with open(path) as stream:
            rows.extend(json.loads(line) for line in stream if line.strip())
    for result in summary(rows):
        print(json.dumps(result))
