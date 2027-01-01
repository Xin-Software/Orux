"""Validate complete Host matrices. Count independent installations separately from turns."""
from collections import Counter
from itertools import product
import json
import sys

from context_cases import cases

ARMS = "managed default retained passive index linked full".split()
MODELS = ["gpt-6-luna", "gpt-6-sol"]
GROUPS = dict(control=["cold","irrelevant","conflict"], active=["active","tool","delayed"],
              displaced=["pressure","switch"], cross=["reset","transfer","revision","linked"])


def validate(rows):
    expected = {(m,a,s,i): t.kind for m,a,s in product(MODELS,ARMS,range(301,305))
                for i,t in enumerate(cases(s))}
    for r in rows:
        key = tuple(r[k] for k in ("model","arm","seed","i"))
        if expected.pop(key, None) != r["kind"]:
            raise ValueError(f"Duplicate or unexpected result {key}")
        if r["calls"] < 1 or r["tokens"] < 1:
            raise ValueError(f"Missing usage {key}")
    if expected:
        raise ValueError(f"Missing {len(expected)} trials")


def report(rows):
    validate(rows)
    print("model arm correct control active displaced cross tokens calls failures probe reads")
    for m,a in product(MODELS,ARMS):
        run = [r for r in rows if r["model"] == m and r["arm"] == a]
        scored = [r for r in run if r["kind"] != "setup"]
        def count(rs):
            return f"{sum(r['correct'] for r in rs)}/{len(rs)}"
        print(m, a, count(scored), *(count([r for r in scored if r["kind"] in kinds])
                                      for kinds in GROUPS.values()),
              *(sum(r[k] for r in run) for k in ("tokens","calls","failed")),
              sum("inspect_once" in r["tools"] for r in run),
              sum(bool(r["read"]) for r in scored))
        print("  ",dict(Counter(r["kind"] for r in scored if not r["correct"])))
        print("  By installation", *(count([r for r in scored if r["seed"] == seed])
                                      for seed in range(301,305)))


if __name__ == "__main__":
    rows = []
    for path in sys.argv[1:]:
        with open(path) as stream:
            rows.extend(json.loads(line.removeprefix("RESULT ")) for line in stream if line.strip())
    report(rows)
