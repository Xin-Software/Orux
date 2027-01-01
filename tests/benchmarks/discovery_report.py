"""Validate and summarise paired Discovery trials without calling a model."""
from collections import Counter
from itertools import product
import json
import sys

from window_cases import sequence

MODELS = ("gpt-6-luna", "gpt-6-sol")
ARMS = ("experience", "knowledge", "combined")
SEEDS = range(401, 405)


def validate(rows):
    trials = {}
    for model, seed in product(MODELS, SEEDS):
        tasks = list(sequence(seed))
        for i, task in enumerate(tasks):
            for arm in (("train",) if i < 24 else ARMS):
                trials[model, seed, arm, i] = task.kind
        trials[model, seed, "discovery", -1] = "cost"
    for row in rows:
        key = row["model"], row["seed"], row["arm"], row["i"]
        if trials.pop(key, None) != row["kind"]:
            raise ValueError(f"Unexpected or duplicate case {key}")
        if row["tokens"] < 1 or row["calls"] < 1:
            raise ValueError(f"Missing usage {key}")
        if row["arm"] == "discovery" and row["states"] != {"done": 6}:
            raise ValueError(f"Incomplete Discovery {key}")
        if row["arm"] == "knowledge" and row["experience"]:
            raise ValueError(f"Unexpected history {key}")
        if row["arm"] == "experience" and row["knowledge"]:
            raise ValueError(f"Unexpected knowledge {key}")
    if trials:
        raise ValueError(f"Missing {len(trials)} rows")


def report(rows):
    validate(rows)
    for model, arm in product(MODELS, ("train", "discovery", *ARMS)):
        data = [r for r in rows if r["model"] == model and r["arm"] == arm]
        tools = Counter()
        for r in data:
            tools.update(r["tools"])
        result = dict(model=model, arm=arm, calls=sum(r["calls"] for r in data),
                      tokens=sum(r["tokens"] for r in data), tools=dict(tools))
        if arm in ARMS:
            reference = {(r["seed"], r["i"]): r["correct"] for r in rows
                         if r["model"] == model and r["arm"] == "experience"}
            result["gains"] = sum(r["correct"] and not reference[r["seed"], r["i"]] for r in data)
            result["losses"] = sum(not r["correct"] and reference[r["seed"], r["i"]] for r in data)
            result["indexed"] = sum(r["knowledge"] > 0 for r in data)
            result["recallTurns"] = sum("recall" in r["tools"] for r in data)
            result["scores"] = [sum(r["correct"] for r in data if r["seed"] == s) for s in SEEDS]
            result["total"] = sum(result["scores"])
            result["groups"] = dict(Counter(r["kind"] for r in data if r["correct"]))
            result["misses"] = dict(Counter(r["i"] for r in data if not r["correct"]))
        elif arm == "discovery":
            result.update({k: sum(r[k] for r in data) for k in ("documents", "revised", "cited")})
        else:
            result["compacted"] = sum(r["compacted"] for r in data)
        yield result


if __name__ == "__main__":
    rows = []
    for path in sys.argv[1:]:
        with open(path) as stream:
            rows.extend(json.loads(line.removeprefix("RESULT ")) for line in stream if line.strip())
    for row in report(rows):
        print(json.dumps(row))
