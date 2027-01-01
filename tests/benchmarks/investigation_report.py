"""Validate complete live traces, then compare paired first attempts and independent repeats."""
from collections import Counter
from itertools import product
import json
from pathlib import Path
from statistics import mean
import sys

from evolution_cases import SEEDS
from frozen_diagnostics import active
from frozen_rank import archive, targets
from investigation import ARMS, cases, plan
from unified_cases import POINTS

MODELS = ("luna","sol")
GROUPS = dict(explicit=("current","ownership","rationale","capacity"),
              implicit=("deploy","route"),feedback=("retry",),reuse=("reuse","resize"),
              absent=("absent",),unnecessary=("override","local"))
SOURCE = dict(deploy="current",retry="current",route="ownership",reuse="rationale",resize="capacity")


def load(folder):
    expected = set(product(MODELS,SEEDS,POINTS,MODELS))
    starters = {}
    rows = []
    for path in sorted(folder.glob("*.jsonl")):
        meta,*trials = map(json.loads,path.read_text().splitlines())
        worker,seed,p = (meta[k] for k in ("worker","seed","point"))
        model = meta["model"].removeprefix("gpt-6-")
        expected.remove((worker,seed,p,model))
        _,redirects,original,digest = archive(worker,seed,p)
        graph,_ = active(worker,seed,p)
        assert meta["archive"]==digest and meta["nodes"]==len(graph) and len(meta["snapshot"])==64
        assert meta["embedding"]>0 and meta["kind"]=="index"
        wanted = set(plan(seed,p))
        labels = cases(seed,p)
        for r in trials:
            case,arm,repeat = r["case"],r["arm"],r["repeat"]
            wanted.remove((case,arm,repeat))
            assert r["kind"]=="trial" and r["correct"]==(r["answer"]==labels[case][1])
            if r.get("rejected"):
                assert r["answer"]=="PROVIDER_REJECTED" and not r["correct"]
            else:
                assert r["tokens"]>0 and r["calls"]>0
            ids = r["cards"]
            assert len(ids)<=3 and set(ids)<=graph.keys()
            assert starters.setdefault((worker,seed,p,case),ids)==ids
            if case in original:
                assert ids==original[case]
            trace = r["trace"]
            assert len(trace)==sum(r["tools"].values())
            reads = [k for a in trace for k in a["ids"]]
            assert set(reads)<=graph.keys() and all(len(a["ids"])<=3 for a in trace)
            searches = [a for a in trace if a["op"] in ("search_memory","batch_search")]
            queries = [q.strip().lower() for a in searches
                       for q in a["args"].get("queries",[a["args"].get("query","")])]
            refs = targets(p,SOURCE.get(case,case),redirects) if case in SOURCE or case in original else []
            edges = set()
            follows = 0
            for a in trace:
                if a["op"]=="open_memory" and a["args"]["id"] in edges:
                    follows += 1
                for k in a["ids"]:
                    edges.update(link["Id"] for link in graph[k]["Body"]["Links"] or [])
            rows.append(dict(**r,reader=model,worker=worker,seed=seed,point=p,
                             used=bool(trace),new=bool(set(reads)-set(ids)),
                             refined=len(set(queries))>1,duplicates=len(reads)-len(set(reads)),
                             paged=any(a["args"].get("cursor",0)>0 for a in searches),
                             batch=any(a["op"]=="batch_search" for a in trace),follows=follows,
                             supported=bool(refs),complete=bool(refs) and set(refs)<=set(ids+reads)))
        assert not wanted
    assert not expected,expected
    return rows


def summarize(rows):
    print("Trials",len(rows),"tokens",sum(r["tokens"] for r in rows),"query embeddings",sum(r["embedding"] for r in rows))
    print("First attempts per arm. Luna, Sol, categories, use, new IDs, refinements, complete IDs, repeats, pages, batches, links, caps, tokens, seconds")
    print(list(GROUPS))
    for arm in ARMS:
        group = [r for r in rows if r["arm"]==arm and r["repeat"]==1]
        print(arm,*[sum(r["correct"] for r in group if r["reader"]==m) for m in MODELS],
              *[sum(r["correct"] for r in group if r["case"] in names) for names in GROUPS.values()],
              *[sum(r[k] for r in group) for k in ("used","new","refined","complete","duplicates",
                                                  "paged","batch","follows","capped")],
              round(mean(r["tokens"] for r in group)),round(mean(r["seconds"] for r in group),2))
    print("Paired gains/losses vs control, supported use, unnecessary use, abstentions on supported questions, "
          "LL LS SL SS (worker first), query embedding tokens, rejected")
    def keyed(arm):
        return {(r["worker"],r["seed"],r["point"],r["reader"],r["case"]):r
                for r in rows if r["arm"]==arm and r["repeat"]==1}
    base = keyed("control")
    for arm in ARMS:
        group = keyed(arm)
        diff = Counter(r["correct"]-base[k]["correct"] for k,r in group.items())
        print(arm,diff[1],diff[-1],sum(r["used"] and r["supported"] for r in group.values()),
              sum(r["used"] and r["case"] in GROUPS["unnecessary"] for r in group.values()),
              sum(r["supported"] and r["answer"]=="UNKNOWN" for r in group.values()),
              *[sum(r["correct"] for r in group.values() if (r["worker"],r["reader"])==(w,m))
                for w,m in product(MODELS,MODELS)],sum(r["embedding"] for r in group.values()),
              sum(r.get("rejected",False) for r in group.values()))
    print("Repeated subset")
    for arm in ("control","investigate","hybrid"):
        group = {(r["worker"],r["seed"],r["point"],r["reader"],r["case"],r["repeat"]):r
                 for r in rows if r["arm"]==arm}
        pairs = [(group[(*k[:-1],1)],r) for k,r in group.items() if k[-1]==2]
        print(arm,len(pairs),Counter((a["correct"],b["correct"]) for a,b in pairs))


if __name__=="__main__":
    summarize(load(Path(sys.argv[1])))
