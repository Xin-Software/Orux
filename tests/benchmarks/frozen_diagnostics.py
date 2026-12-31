"""Locate numeric evidence, including duplicate facts outside the canonical source nodes."""
from collections import Counter
from functools import lru_cache
import json
from pathlib import Path
import re
import sys

from frozen_rank import ARCHIVE, archive, links
from unified_cases import history


@lru_cache(None)
def active(worker,seed,point):
    graph, redirects, _, _ = archive(worker,seed,point)
    for i,(msg,fixture) in enumerate(history(seed)[0][:point],1):
        graph[f"m{i}"] = dict(Id=f"m{i}",Revision=1,Updated=0,Sources=[i],Body=dict(Title=msg[:96],Description="OK",
                                                   Content=msg+" "+fixture,Links=None))
    return {k:n for k,n in graph.items() if k not in redirects},redirects


def classify(row):
    if row["correct"]:
        return "correct"
    if row["expected"]=="UNKNOWN":
        return "unsupported"
    graph,redirects = active(row["worker"].removeprefix("gpt-6-"),row["seed"],row["point"])
    required = {row["expected"]}
    if row["case"]=="capacity":
        turns = history(row["seed"])[0]
        required = {re.search(r"(\d+) slots|([0-9]+) shared",turns[i][0])[0].split()[0]
                    for i in (13,row["point"]-12)}
    def values(ids,full):
        found = set()
        for key in ids:
            if key not in graph:
                continue
            n = graph[key]
            b = n["Body"]
            pieces = [b["Title"],b["Description"]]
            if full:
                pieces.append(b["Content"])
                for link in links(n,graph,redirects):
                    pieces.extend(link[k] for k in ("title","description","relationship"))
            found.update(re.findall(r"(?<!\w)\d+(?!\w)"," ".join(pieces)))
        return found
    if not required<=values(graph,True):
        return "missing"
    offered = values(row["cards"],row["arm"] in ("oracle","expanded"))
    if required<=offered|values(row["reads"],True):
        return "visible"
    if required<=values(row["cards"]+row["reads"],True):
        return "unopened"
    return "outside"


if __name__=="__main__":
    old = [json.loads(line) for path in ARCHIVE.glob("*.jsonl") for line in path.read_text().splitlines()]
    new = [json.loads(line) for path in Path(sys.argv[1]).glob("*.jsonl") for line in path.read_text().splitlines()]
    for extra in (0,512,2048):
        rows = [r for r in old+new if r.get("extra",0)==extra and r["kind"]=="trial"
                and (r.get("arm")=="forget" or "extra" in r)]
        for arm in sorted({r["arm"] for r in rows}):
            print(extra,arm,dict(Counter(classify(r) for r in rows if r["arm"]==arm)))
