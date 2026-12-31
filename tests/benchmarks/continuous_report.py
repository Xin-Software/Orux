"""Verify the complete two-seed experiment before reporting forecast and decision accuracy."""
import argparse
from collections import defaultdict
from hashlib import sha256
import json
from pathlib import Path
from statistics import mean

from continuous import ARMS, FAMILIES, MODELS, SEEDS, calibrate, tasks


def validate(rows):
    results = {}
    for row in rows:
        key = row["model"], row["seed"], row["arm"], row["index"]
        if key in results or not row["live"] or row["outputPolicy"] != "automatic":
            raise ValueError(f"Duplicate or invalid trial {key}")
        results[key] = row
    for model in MODELS:
        for seed in SEEDS:
            for arm in ARMS:
                past = defaultdict(list)
                for i, trial in enumerate(tasks(seed)):
                    key = model, seed, arm, i
                    row = results.get(key)
                    if not row or (row["step"], row["family"], row["promptHash"]) != (
                            trial.step, trial.family, sha256(trial.text.encode()).hexdigest()):
                        raise ValueError(f"Missing or mismatched task {key}")
                    previous = past[trial.family]
                    count = 0 if arm in ("control", "calibrated") else len(previous)
                    raw = row["rawConfidence"]
                    if arm == "calibrated":
                        other = results[model, seed, "control", i]
                        if any(other[k] != row[k] for k in ("rawConfidence", "forecastCorrect", "forecastTokens")):
                            raise ValueError(f"Unmatched forecast {key}")
                    expected = calibrate(raw, previous) if arm == "calibrated" else raw
                    loss = round((expected/100-row["forecastCorrect"])**2, 8)
                    if (row["confidence"] != expected or row["brier"] != loss or row["historyCount"] != count
                            or row["forecastReused"] != (arm == "calibrated")):
                        raise ValueError(f"Invalid feedback or score {key}")
                    previous.append(dict(correct=row["forecastCorrect"]))
    if len(results) != len(MODELS)*len(SEEDS)*len(ARMS)*len(list(tasks(SEEDS[0]))):
        raise ValueError("Unexpected extra trials")


def summary(rows):
    groups = defaultdict(list)
    for row in rows:
        groups[row["seed"], row["family"]].append(row)
    deltas = []
    for series in groups.values():
        seq = sorted(series, key=lambda r: r["step"])
        deltas.extend(b["confidence"]-a["confidence"] for a, b in zip(seq, seq[1:])
                      if not a["forecastCorrect"] and b["step"] == a["step"]+1)
    return dict(n=len(rows), predicted=sum(r["forecastCorrect"] for r in rows),
                correct=sum(r["correct"] for r in rows), confidence=round(mean(r["confidence"] for r in rows), 2),
                brier=round(mean(r["brier"] for r in rows), 4), tokens=sum(r["totalTokens"] for r in rows),
                seconds=round(mean(r["totalSeconds"] for r in rows), 2), afterErrors=len(deltas),
                meanChangeAfterError=round(mean(deltas), 2) if deltas else None)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("logs", nargs="+", type=Path)
    args = parser.parse_args()
    records = [json.loads(line[7:]) for path in args.logs for line in path.read_text().splitlines()
               if line.startswith("RESULT ")]
    validate(records)
    for model in MODELS:
        for arm in ARMS:
            part = [r for r in records if r["model"] == model and r["arm"] == arm]
            print(json.dumps(dict(model=model, arm=arm, overall=summary(part),
                families={f: summary([r for r in part if r["family"] == f]) for f in FAMILIES})))
