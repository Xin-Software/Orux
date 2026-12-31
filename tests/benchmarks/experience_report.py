"""Validate all matched slots and report scores by source of evidence."""
import argparse
from collections import Counter
import json
from pathlib import Path
from statistics import mean

from experience import ARMS, MODELS, SEEDS, STORED, record, sequence


def validate(rows):
    index = {}
    for row in rows:
        k = row["model"], row["arm"], row["seed"], row["index"]
        if k in index or not row["live"] or row["outputPolicy"] != "automatic":
            raise ValueError(f"Invalid or duplicate row {k}")
        index[k] = row
    for seed in SEEDS:
        for i, trial in enumerate(sequence(seed)):
            for model in MODELS:
                for arm in ARMS:
                    k = model, arm, seed, i
                    row = index.pop(k, None)
                    if row is None or (row["step"], row["family"]) != (trial.step, trial.family):
                        raise ValueError(f"Missing task {k}")
                    args = argparse.Namespace(model=model, arm=arm, live=True, seed=seed)
                    if row["taskHash"] != record(args, trial, i)["taskHash"]:
                        raise ValueError(f"Unmatched task {k}")
                    if arm in STORED and not row.get("saved"):
                        raise ValueError(f"Missing memory {k}")
    if index:
        raise ValueError("Unexpected extra trials")


def summary(rows):
    return dict(n=len(rows), correct=sum(r["correct"] for r in rows),
                predicted=sum(r.get("forecastCorrect", False) for r in rows),
                valid=sum(r["valid"] for r in rows),
                tokens=sum(r["totalTokens"] for r in rows),
                meanSeconds=round(mean(r["totalSeconds"] for r in rows), 2),
                decisionsWithPriorEvidence=sum(bool(r.get("relevantMarkers")) for r in rows),
                tools=Counter(t for r in rows for t in r["tools"]))


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("logs", nargs="+", type=Path)
    args = parser.parse_args()
    trials = [json.loads(line[7:]) for log in args.logs for line in log.read_text().splitlines()
              if line.startswith("RESULT ")]
    validate(trials)
    for model in MODELS:
        for arm in ARMS:
            part = [r for r in trials if r["model"] == model and r["arm"] == arm]
            print(json.dumps(dict(model=model, arm=arm, overall=summary(part),
                  private=summary([r for r in part if r["family"] in ("stable", "shift")]),
                  explicit=summary([r for r in part if r["family"] in ("deadline", "screening")]),
                  noisy=summary([r for r in part if r["family"] == "noisy"]))))
