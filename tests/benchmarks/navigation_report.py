"""Verify all frozen graph comparisons and recompute reachability and navigation behaviour."""
from itertools import product
import json
from pathlib import Path
from statistics import mean
import sys

from evolution_cases import SEEDS
from frozen_diagnostics import active
from frozen_rank import archive
from investigation import cases
from investigation_report import MODELS
from navigation import PHASES, adjacency, controlled, original, provenance, reach, structure, unique
from unified_cases import POINTS, history


def behavior(row,adj):
    seen = set()
    known = set(row["cards"])
    via = {}
    searches = reads = follows = reverse = suppressed = multi = 0
    depth = {}
    for i,step in enumerate(row["trace"]):
        op,ids = step["op"],step["ids"]
        assert set(ids)<=adj.keys()
        if op=="invalid":
            continue
        if op in ("search","search_memory"):
            searches += 1
            assert row["arm"]!="only" or i==0
            known.update(ids)
        if op=="search":
            continue
        if row["arm"]=="pages":
            reads += len(ids)
            follows += sum(k in via for k in ids if k not in seen and op=="open_memory")
            seen.update(ids)
            known.update(ids)
            fresh = ids
        else:
            assert op=="read" and set(ids)<=known
            fresh = list(dict.fromkeys(k for k in ids if k not in seen))
            assert fresh==step["fresh"] and step["via"]=={k:via[k] for k in fresh if k in via}
            suppressed += len(ids)-len(fresh)
            reads += len(fresh)
            multi += len(set(ids))>1
            seen.update(fresh)
            for k in fresh:
                depth[k] = 0
                if k in via:
                    follows += 1
                    reverse += adj[via[k]][k][0]=="in"
                    depth[k] = depth[via[k]]+1
        for k in fresh:
            for dest in adj[k]:
                if dest not in known:
                    via[dest] = k
                known.add(dest)
    return dict(searches=searches,reads=reads,follows=follows,reverse=reverse,
                suppressed=suppressed,multi=multi,depth=max(depth.values(),default=0))


def load(folder):
    jobs = set(product(MODELS,SEEDS,POINTS,PHASES))
    bodies,starters = {},{}
    rows,stats,workers = [],[],[]
    for path in sorted(folder.glob("*.jsonl")):
        meta,*records = map(json.loads,path.read_text().splitlines())
        w,s,p,phase = (meta[k] for k in ("worker","seed","point","phase"))
        jobs.remove((w,s,p,phase))
        key = w,s,p
        graph,d = active(w,s,p)
        _,_,old,digest = archive(w,s,p)
        assert meta["archive"]==digest and len(meta["snapshot"])==64
        # Host creates fresh tool call IDs and timings in surviving shell records.
        # Each job asserts the full hash on every trial. Across jobs compare only stable captures.
        has_receipt = any(fixture and f"m{i}" in graph for i,(_,fixture) in enumerate(history(s)[0][:p],1))
        if not has_receipt:
            assert bodies.setdefault(key,meta["bodies"])==meta["bodies"]
        assert len(meta["bodies"])==64
        base = unique(original(graph,d))
        overlays = {"original":base}
        if phase=="A":
            assert not meta["consulted"]
            overlays["rich"] = unique(base+controlled(p,d)+provenance(graph,d,{}))
        else:
            assert meta["consulted"]
            for dst,ids in meta["consulted"].items():
                assert all(int(k[1:])<int(dst[1:])<=p for k in ids)
            auto = unique(base+provenance(graph,d,meta["consulted"]))
            overlays["automatic"] = auto
            for name in MODELS:
                r, = [v for v in records if v["kind"]=="maintenance" and v["name"]==name]
                assert r["tokens"]>0 and len(r["added"])<=min(60,r["proposed"])
                assert all(a in graph and b in graph and a!=b and label for a,b,label in r["added"])
                overlays[name] = auto+r["added"]
                workers.append(r)
        for name,edges in overlays.items():
            r, = [v for v in records if v["kind"]=="graph" and v["name"]==name]
            assert r==dict(kind="graph",name=name,**structure(graph,edges))
            if phase=="A" or name!="original":
                stats.append(dict(**r,worker=w,seed=s,point=p))
        tasks = cases(s,p)
        wanted = set(product(PHASES[phase],MODELS,tasks))
        for r in records:
            if r["kind"]!="trial":
                continue
            arm,model,case = r["arm"],r["model"].removeprefix("gpt-6-"),r["case"]
            wanted.remove((arm,model,case))
            name = ("original" if arm in ("pages","outgoing","both") else "rich") if phase=="A" else arm
            adj = adjacency(graph,overlays[name],arm not in ("outgoing","pages"))
            assert set(r["cards"])<=graph.keys() and len(r["cards"])<=3
            assert starters.setdefault((key,case),r["cards"])==r["cards"]
            assert case not in old or old[case]==r["cards"]
            assert r["distance"]==reach(adj,r["cards"],p,case,d)
            assert r["correct"]==(r["answer"]==tasks[case][1])
            assert r["rejected"]==(r["answer"]=="PROVIDER_REJECTED")
            assert r["tokens"]>0 or r["rejected"]
            assert len(r["trace"])==sum(r["tools"].values())
            rows.append(dict(**r,worker=w,seed=s,point=p,reader=model,**behavior(r,adj)))
        assert not wanted
    assert not jobs,jobs
    return rows,stats,workers


def report(rows,stats,workers):
    print("Attempts",len(rows),"reader tokens",sum(r["tokens"] for r in rows))
    print("Structure by graph across checkpoints: nodes, edges, isolated, components, sum largest, max degree")
    for name in ("original","rich","automatic",*MODELS):
        g = [v for v in stats if v["name"]==name]
        print(name,*[sum(v[k] for v in g) for k in ("nodes","edges","isolated","components","largest")],
              max(v["maximum"] for v in g))
    for name in MODELS:
        g = [v for v in workers if v["name"]==name]
        print(name,"proposals, accepted, tokens",sum(v["proposed"] for v in g),
              sum(len(v["added"]) for v in g),sum(v["tokens"] for v in g))
    print("Luna Sol total, reached /108, searches, bodies, followed, incoming, multi, suppressed, "
          "trials with follows, depth>=2, caps, rejections, mean tokens, seconds")
    for arm in PHASES["A"]+PHASES["B"]:
        g = [r for r in rows if r["arm"]==arm]
        print(arm,*[sum(r["correct"] for r in g if r["reader"]==m) for m in MODELS],
              sum(r["correct"] for r in g),
              sum(r["distance"] not in (None,-1) for r in g if r["reader"]=="sol"),
              *[sum(r[k] for r in g) for k in ("searches","reads","follows","reverse","multi","suppressed")],
              sum(r["follows"]>0 for r in g),sum(r["depth"]>=2 for r in g),
              sum(r["capped"] for r in g),sum(r["rejected"] for r in g),
              round(mean(r["tokens"] for r in g)),round(mean(r["seconds"] for r in g),2))


    print("Cross-model counts by original author and reader (LL, LS, SL, SS), then by seed and invalid calls")
    for arm in PHASES["A"]+PHASES["B"]:
        g = [r for r in rows if r["arm"]==arm]
        print(arm,*[sum(r["correct"] for r in g if (r["worker"],r["reader"])==pair)
                    for pair in product(MODELS,MODELS)],
              *[sum(r["correct"] for r in g if r["seed"]==s) for s in SEEDS],
              sum(t["op"]=="invalid" for r in g for t in r["trace"]))


if __name__=="__main__":
    report(*load(Path(sys.argv[1])))
