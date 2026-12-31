"""Verify paired trials and summarize foreground performance without model grading."""
from collections import Counter
from itertools import product
import json
from pathlib import Path
from statistics import mean
import sys

from frozen_rank import ARMS, archive, targets, resolve
from horizon_cases import probes
from unified_cases import history, POINTS
from evolution_cases import SEEDS

MODELS = ("gpt-6-luna","gpt-6-sol")


def verify(rows):
    wanted = set()
    copies = {}
    for worker,seed,point in product(("luna","sol"),SEEDS,POINTS):
        for extra in ([0,512,2048] if point==128 else [0]):
            key = worker,seed,point,extra
            wanted.add((*key,"index"))
            for case in (probes(seed) if extra==2048 else history(seed)[1][point]):
                if extra==2048 and worker=="luna":
                    for model in MODELS:
                        wanted.add((*key,"tail",case,model))
                wanted.add((*key,"rank",case))
                for model,arm in product(MODELS,ARMS if not extra else ("native","expanded")):
                    wanted.add((*key,"trial",case,model,arm))
    for r in rows:
        key = tuple(r[k] for k in ("worker","seed","point","extra"))
        if copies.setdefault(key,r["snapshot"])!=r["snapshot"]:
            raise ValueError("Unpaired state")
        worker,seed,point,extra = key
        key += (r["kind"],)
        if r["kind"]=="index":
            nodes,redirects,_,digest = archive(worker,seed,point)
            if (r["archive"]!=digest or r["nodes"]!=point+extra+len(nodes)-len(redirects)
                    or r["embeddingTokens"]<=0):
                raise ValueError("Wrong graph")
        else:
            case = r["case"]
            key += (case,)
            if r["kind"]=="rank":
                redirects = archive(worker,seed,point)[1]
                refs = ([resolve(f"m{i}",redirects) for i in probes(seed)[case][2]]
                        if extra==2048 else targets(point,case,redirects))
                if r["targets"]!=refs:
                    raise ValueError("Wrong evidence")
            else:
                key += (r["model"],) if r["kind"]=="tail" else (r["model"],r["arm"])
                expected = (probes(seed) if extra==2048 else history(seed)[1][point])[case][1]
                if (r["expected"]!=expected or r["correct"]!=(r["answer"]==expected)
                        or r["tokens"]<=0 or r.get("arm")=="expanded" and r["cardBytes"]>4096):
                    raise ValueError("Incorrect trial")
        if key not in wanted:
            raise ValueError(f"Unexpected or duplicate {key}")
        wanted.remove(key)
    if wanted:
        raise ValueError(f"Missing {len(wanted)} observations")


def summarize(rows):
    verify(rows)
    for extra in (0,512,2048):
        subset = [r for r in rows if r["extra"]==extra]
        tail = [r for r in subset if r["kind"]=="tail"]
        if tail:
            print("Managed tail",sum(r["correct"] for r in tail),len(tail))
        ranks = [r for r in subset if r["kind"]=="rank" and r["targets"]]
        print("Additional records",extra,"questions with evidence",len(ranks))
        for mode in ranks[0]["ranks"]:
            print(mode,"complete top three",sum(all(i and i<=3 for i in r["ranks"][mode]) for r in ranks))
        trials = [r for r in subset if r["kind"]=="trial"]
        for arm in ARMS:
            group = [r for r in trials if r["arm"]==arm]
            if not group:
                continue
            print(arm,len(group),*[sum(r["correct"] for r in group if r["model"]==m) for m in MODELS],
                  *[round(mean(r[k] for r in group),2) for k in ("tokens","seconds","cardBytes","calls")],
                  "errors",dict(Counter(r["case"] for r in group if not r["correct"])))


if __name__=="__main__":
    summarize([json.loads(line) for path in Path(sys.argv[1]).glob("*.jsonl")
               for line in path.read_text().splitlines()])
