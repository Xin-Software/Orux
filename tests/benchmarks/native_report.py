"""Verify the complete Host matrix, exact-match controls and paired comparison with Stage 3.18."""
from collections import Counter
from itertools import product
import json
from pathlib import Path
from statistics import mean
import sys
from tempfile import TemporaryDirectory

from investigation import cases
from navigation_report import MODELS, PHASES, SEEDS, POINTS, load, report
from unified_cases import cold


def controls(folder):
    expected = set()
    for seed,model in product(SEEDS,MODELS):
        for arm in ("native-cold","managed-cold"):
            expected.update((seed,model,0,arm,k) for k in cold(seed))
        for point in POINTS:
            expected.update((seed,model,point,"managed-history",k) for k in cases(seed,point))
    rows = []
    for path in sorted((folder/"controls").glob("*.jsonl")):
        for line in path.read_text().splitlines():
            r = json.loads(line)
            s,m,p,arm,k = r["seed"],r["model"].removeprefix("gpt-6-"),r["point"],r["arm"],r["case"]
            expected.remove((s,m,p,arm,k))
            _,answer = (cases(s,p) if p else cold(s))[k]
            assert r["expected"]==answer and r["correct"]==(r["answer"]==answer) and r["tokens"]>0
            rows.append(dict(**r,reader=m))
    assert not expected
    for arm in ("managed-cold","native-cold","managed-history"):
        for m in MODELS:
            group = [r for r in rows if r["arm"]==arm and r["reader"]==m]
            print(arm,m,sum(r["correct"] for r in group),len(group),round(mean(r["tokens"] for r in group)))


def compare(rows,previous):
    def key(r):
        return tuple(r[k] for k in ("worker","seed","point","case","reader"))
    old = {(key(r),r["arm"]):r for r in previous}
    now = {(key(r),r["arm"]):r for r in rows}
    assert old.keys()==now.keys()
    print("Arm, gains and losses against prior results, native invalid calls, exact control passes")
    for arm in PHASES["A"]+PHASES["B"]:
        pairs = [(r,old[k]) for k,r in now.items() if r["arm"]==arm]
        errors = Counter(t.get("error","invalid") for r,_ in pairs for t in r["trace"] if t["op"]=="invalid")
        print(arm,sum(r["correct"] and not p["correct"] for r,p in pairs),
              sum(p["correct"] and not r["correct"] for r,p in pairs),dict(errors),
              sum(r["correct"] for r,_ in pairs if r["case"] in ("local","absent","override")))
    for base,arm in (("both","free"),("automatic","luna"),("automatic","sol")):
        pairs = [(now[key(r),base],r) for r in rows if r["arm"]==arm]
        print(base,arm,"gained",sum(b["correct"] and not a["correct"] for a,b in pairs),
              "lost",sum(a["correct"] and not b["correct"] for a,b in pairs))
        print("By seed",*[sum(b["correct"]-a["correct"] for a,b in pairs if a["seed"]==s) for s in SEEDS])


def verified(folder):
    # Keep the original raw traces. Score the replacement control as a separate replay.
    violations = total = 0
    with TemporaryDirectory() as tmp:
        for path in folder.glob("*.jsonl"):
            rows = list(map(json.loads,path.read_text().splitlines()))
            if rows[0]["phase"]=="A":
                other = list(map(json.loads,(folder/"strict"/path.name).read_text().splitlines()))
                for k in ("seed","point","worker","phase","archive","consulted"):
                    assert rows[0][k]==other[0][k]
                assert len(other[0]["snapshot"])==len(other[0]["bodies"])==64
                assert [r for r in rows if r["kind"]=="graph"]==[r for r in other if r["kind"]=="graph"]
                previous = [r for r in rows if r.get("arm")=="only"]
                strict = [r for r in other if r["kind"]=="trial"]
                assert len(previous)==len(strict)==24 and all(r["arm"]=="only" for r in strict)
                assert [(r["model"],r["case"],r["cards"]) for r in previous]==[
                    (r["model"],r["case"],r["cards"]) for r in strict]
                total += len(previous)
                violations += sum(any(t["op"]=="search" for t in r["trace"][1:]) for r in previous)
                rows = [r for r in rows if r.get("arm")!="only"]+strict
            (Path(tmp)/path.name).write_text("".join(json.dumps(r)+"\n" for r in rows))
        print("Parallel control replaced",total,"trials, including",violations,"out-of-order searches")
        return load(Path(tmp))


if __name__=="__main__":
    folder = Path(sys.argv[1])
    controls(folder)
    rows,stats,workers = verified(folder)
    report(rows,stats,workers)
    compare(rows,load(folder.parents[1]/"graph-navigation"/"2027-01-01-host")[0])
