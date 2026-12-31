"""Check complete native Host comparisons. Fail closed on duplicate or missing turns."""
from collections import Counter
from itertools import product
import json
import statistics
import sys

from context_cases import cases

ARMS = ["managed","default","extract","native","wide"]
MODELS = ["gpt-6-luna","gpt-6-sol"]
GROUPS = [[0,8,18],[2,4,9],[11,14],[15,16,17,20],[22,23]]


def validate(rows):
    expected = {}
    for m,a,s in product(MODELS,ARMS,range(301,305)):
        for i,k in enumerate([t.kind for t in cases(s)]+["setup","rule","recheck"]):
            expected[m,a,s,i] = k
        if a in ("extract","managed"):
            expected[m,a,s,None] = "cost"
    for r in rows:
        key = r["model"],r["arm"],r["seed"],r.get("i")
        if expected.pop(key,None)!=r["kind"]:
            raise ValueError(f"Unexpected or duplicate record {key}")
        if r.get("status")=="handled" and (not r["calls"] or not r["tokens"]):
            raise ValueError(f"Missing usage {key}")
    if expected:
        raise ValueError(f"Missing {len(expected)} records")


def summary(rows):
    validate(rows)
    for m,a in product(MODELS,ARMS):
        data = [r for r in rows if r["model"]==m and r["arm"]==a]
        turns = [r for r in data if r["kind"]!="cost"]
        scored = [r for r in turns if r["kind"]!="setup"]
        yield dict(model=m,arm=a,total=sum(r["correct"] for r in scored),
                   groups=[sum(r["correct"] for r in scored if r["i"] in ids) for ids in GROUPS],
                   seeds=[sum(r["correct"] for r in scored if r["seed"]==s) for s in range(301,305)],
                   missed=dict(Counter(r["kind"] for r in scored if not r["correct"])),
                   failures=dict(Counter(r["status"] for r in turns if r["status"]!="handled")),
                   calls=sum(r["calls"] for r in data),tokens=sum(r["tokens"] for r in data),
                   p95=round(statistics.quantiles([r["seconds"] for r in turns],n=20,method="inclusive")[18],2),
                   probe=sum("shell" in r["tools"] or "inspect_once" in r["tools"] for r in turns),
                   recall=sum("recall" in r["tools"] for r in scored),
                   tools=sum(r["correct"] for r in scored if r["i"] in (4,11,23)))


if __name__=="__main__":
    rows=[]
    for path in sys.argv[1:]:
        with open(path) as stream:
            rows.extend(json.loads(line.removeprefix("RESULT ")) for line in stream if line.strip())
    for result in summary(rows):
        print(json.dumps(result))
