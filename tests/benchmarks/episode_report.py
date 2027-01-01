"""Validate one complete comparison. Sum generator usage once per installation."""
from collections import Counter
from itertools import product
import json
import statistics
import sys

from context_cases import cases

ARMS = "managed default linked extract foreground background discovery".split()
MODELS = ["gpt-6-luna","gpt-6-sol"]
SEEDS = range(301,305)
GROUPS = [[0,8,18],[2,4,9],[11,14],[15,16,17,20],[22,23]]


def validate(rows):
    expected = {}
    for m,a,s in product(MODELS,ARMS,SEEDS):
        kinds = [t.kind for t in cases(s)] + ["setup","rule","recheck"]
        for i,k in enumerate(kinds):
            expected[m,a,s,i] = k
        expected[m,a,s,None] = "cost"
    for r in rows:
        key = (r["model"],r["arm"],r["seed"],r.get("i"))
        if expected.pop(key,None) != r["kind"]:
            raise ValueError(f"Duplicate or unexpected trial {key}")
        if r["kind"]=="cost":
            if r["arm"] not in ARMS[:3] and r["nodes"].get("turn")!=24:
                raise ValueError(f"Missing transcript {key}")
        elif r["status"]=="handled" and (not r["calls"] or not r["tokens"]):
            raise ValueError(f"Missing usage {key}")
    if expected:
        raise ValueError(f"Missing {len(expected)} trials")


def summary(rows):
    validate(rows)
    for m,a in product(MODELS,ARMS):
        run = [r for r in rows if r["model"]==m and r["arm"]==a]
        costs = [r for r in run if r["kind"]=="cost"]
        turns = [r for r in run if r["kind"]!="cost"]
        scored = [r for r in turns if r["kind"]!="setup"]
        groups = [sum(r["correct"] for r in scored if r["i"] in ids) for ids in GROUPS]
        yield dict(model=m,arm=a,total=sum(groups),groups=groups,
                   seeds=[sum(r["correct"] for r in scored if r["seed"]==s) for s in SEEDS],
                   missed=dict(Counter(r["kind"] for r in scored if not r["correct"])),
                   failed=sum(r["status"]!="handled" for r in turns),
                   calls=sum(r["calls"] for r in run),tokens=sum(r["tokens"] for r in run),
                   generation=sum(r["tokens"] for r in costs),
                   latency95=round(statistics.quantiles([r["seconds"] for r in turns],n=20,method="inclusive")[18],2),
                   seconds=round(sum(r["seconds"] for r in turns),2),
                   restored=sum("restore_memory" in r["tools"] for r in scored),
                   knowledge=sum(r.get("nodes",{}).get("knowledge",0) for r in costs),
                   presented=sum(bool(r["knowledge"]) for r in scored),
                   fetched=sum("knowledge" in r["received"] for r in scored),
                   pending=sum(r.get("pending",0) for r in costs),
                   errors=[e for r in costs for e in r.get("errors",[])])


if __name__ == "__main__":
    records = []
    for name in sys.argv[1:]:
        with open(name) as stream:
            records.extend(json.loads(line.removeprefix("RESULT ")) for line in stream if line.strip())
    for record in summary(records):
        print(json.dumps(record))

