"""Validate the matched navigation trial, then separate control and evidence questions."""
from collections import Counter
from itertools import product
import json
import sys

from retrieval_report import MODELS, QUESTIONS, SIZES, foreground, learning, validate

ARMS = [("experience", "none"), ("navigation", "none"),
        *product(("previous", "maintenance", "progressive"), MODELS)]
ALL = {**QUESTIONS, 25: "control", 31: "tool", 40: "history", 41: "rationale"}


def summary(rows):
    validate(rows, ARMS, ALL)
    for policy, worker in ARMS:
        group = [r for r in rows if (r["policy"], r["worker"]) == (policy, worker)]
        snapshots = [r for r in group if r["kind"] == "learning"]
        yield dict(policy=policy, worker=worker, **learning(snapshots))
        for model in MODELS:
            data = [r for r in group if r.get("model") == model]
            actions = Counter(a for r in data for a in r["actions"])
            if any(len(r["actions"]) != r["tools"].get("recall", 0) for r in data):
                raise ValueError("Untracked recall call")
            memory = [r for r in data if r["kind"] != "control"]
            sources = {30: 3, 31: 3, 40: 0, 41: 31}
            probes = {}
            for case, event in sources.items():
                selected = [r for r in data if r["case"] == case]
                probes[case] = dict(called=sum(bool(r["actions"]) for r in selected),
                                    raw=sum(f"train-{event}" in r["evidence"] for r in selected))
            yield dict(policy=policy, worker=worker, model=model, probes=probes, **foreground(data),
                       memory=sum(r["correct"] for r in memory),
                       original=sum(r["correct"] for r in data if r["case"] in QUESTIONS),
                       sizes=[sum(r["correct"] for r in data if r["size"] == n) for n in SIZES],
                       actions=dict(actions), delivered=sum(bool(r["evidence"]) for r in data),
                       outcomes={i:sum(r["correct"] for r in data if r["case"] == i) for i in ALL})


if __name__ == "__main__":
    rows = []
    for path in sys.argv[1:]:
        with open(path) as stream:
            rows.extend(json.loads(line) for line in stream if line.strip())
    for result in summary(rows):
        print(json.dumps(result))
