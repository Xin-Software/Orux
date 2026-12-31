"""Check raw Host logs, reconstruct graph changes and render the stored summary bodies."""
from collections import Counter
from itertools import product
import json
from pathlib import Path
import sys

from evolution_cases import SEEDS
from unified_cases import POINTS, cold, history

MODELS = ("gpt-6-luna","gpt-6-sol")
WORKERS = ("none",*MODELS)


def target(key, redirects):
    seen=set()
    while key in redirects:
        if key in seen:
            raise ValueError("Redirect cycle")
        seen.add(key)
        key=redirects[key]
    return key


def verify(rows):
    expected=set()
    copies={}
    for worker,seed in product(WORKERS,SEEDS):
        turns,questions=history(seed)
        for point in range(8,len(turns)+1,8):
            expected.add((worker,seed,point,"snapshot"))
            if worker!="none":
                expected.add((worker,seed,point,"window"))
        arms=("unmanaged","managed-history") if worker=="none" else ("forget","retained")
        for point,model,arm in product(POINTS,MODELS,arms):
            for case in questions[point]:
                expected.add((worker,seed,point,"trial",arm,model,case))
        if worker=="none":
            for model,arm,case in product(MODELS,("managed-cold","orux-cold"),cold(seed)):
                expected.add((worker,seed,0,"trial",arm,model,case))
    for r in rows:
        worker,seed,point,kind=(r[k] for k in ("worker","seed","point","kind"))
        key=(worker,seed,point,kind)
        if kind=="memory":
            if worker not in MODELS or seed not in SEEDS or point not in range(8,129,8):
                raise ValueError(key)
            continue
        if kind=="window":
            if r["tokens"]<=0 or r["events"]!=[f"train-{i}" for i in range(point-8,point)]:
                raise ValueError(key)
        if kind=="trial":
            key+=(r["arm"],r["model"],r["case"])
            tasks=history(seed)[1][point] if point else cold(seed)
            answer=tasks[r["case"]][1]
            if r["expected"]!=answer or r["correct"]!=(r["answer"]==answer) or r["tokens"]<=0:
                raise ValueError(key)
            if point and r["arm"]!="managed-history":
                if copies.setdefault(key[:5],r["snapshot"])!=r["snapshot"]:
                    raise ValueError("Changed probe database")
        if key not in expected:
            raise ValueError(f"Unexpected or repeated row {key}")
        expected.remove(key)
    if expected:
        raise ValueError(f"Missing {len(expected)} rows")


def render(path,rows):
    seed,worker=rows[0]["seed"],rows[0]["worker"]
    turns,_=history(seed)
    pages=[f"# {worker} · history {seed}",f"[Raw evidence]({path.name})",
           "The JSON blocks contain the current authored revisions observed after each window.",
           "The table counts active memories and cumulative redirects. The source list reproduces the training inputs."]
    table=["| Exchanges | Active | Authored identities | Redirects |","|---:|---:|---:|---:|"]
    revisions=[]
    previous={}
    redirects={}
    for r in rows:
        if (r["seed"],r["worker"])!=(seed,worker):
            raise ValueError("Mixed log")
        if r["kind"]=="memory":
            doc=r["node"]
            key=doc["Id"]
            if doc["Revision"]<=previous.get(key,0) or not doc["Sources"]:
                raise ValueError("Invalid revision")
            if not all(1<=i<=r["point"] for i in doc["Sources"]):
                raise ValueError("Later source")
            previous[key]=doc["Revision"]
            revisions.append(doc)
            value=json.dumps(doc,ensure_ascii=False,indent=2)
            fence=chr(96)*4
            while fence in value:
                fence+=chr(96)
            pages.append(f"### {key} v{doc['Revision']} after {r['point']} exchanges")
            pages.append(fence+"json\n"+value+"\n"+fence)
        if r["kind"]=="snapshot":
            point=r["point"]
            if not redirects.items()<=r["redirects"].items():
                raise ValueError("Lost alias")
            redirects=r["redirects"]
            ids=set(previous)|{f"m{i+1}" for i in range(point)}
            if not set(redirects)<=ids or any(target(k,redirects) not in ids for k in redirects):
                raise ValueError("Orphan redirect")
            if r["active"]!=len(ids)-len(redirects) or len(previous)!=r["summaries"]:
                raise ValueError("Inconsistent node counts")
            table.append(f"| {point} | {r['active']} | {len(previous)} | {len(redirects)} |")
    for node in revisions:
        for link in node["Body"].get("Links") or []:
            if target(link["Id"],redirects) not in ids:
                raise ValueError("Orphan link")
    pages.insert(4,"\n".join(table))
    pages.append("## Final redirects")
    pages.append("\n".join(f"- {k} → {target(k,redirects)}" for k in sorted(redirects)) or "None.")
    pages.append("## Source exchanges")
    for i,(message,fixture) in enumerate(turns,1):
        pages.extend([f"### m{i}",message+(f"\n\nShell output · {fixture}" if fixture else "")])
    return "\n\n".join(pages)+"\n"



def audit(rows):
    """Measure literal coverage independently from link IDs and graph metadata."""
    import re
    def codes(text):
        return set(re.findall(r"(?<!\d)\d{4,5}(?!\d)", text))
    turns,_=history(rows[0]["seed"])
    summaries={}
    for row in rows:
        if row["kind"]=="memory":
            node=row["node"]
            summaries[node["Id"]]=node["Body"]
        if row["kind"]!="snapshot" or row["point"] not in POINTS:
            continue
        raw={f"m{i}":m+" "+f for i,(m,f) in enumerate(turns[:row["point"]],1)}
        redirects=row["redirects"]
        active={k:b for k,b in summaries.items() if k not in redirects}
        original=codes(" ".join(raw.values()))
        bodies=[" ".join(b[key] for key in ("Title","Description","Content"))
                for b in active.values()]
        available=codes(" ".join(bodies+[v for k,v in raw.items() if k not in redirects]))
        yield dict(point=row["point"],identifiers=len(original),missing=sorted(original-available),
                   extra=sorted(available-original),links=sum(len(b.get("Links") or []) for b in active.values()))


def summary(rows):
    verify(rows)
    for w in WORKERS:
        batch=[r for r in rows if r["worker"]==w]
        windows=[r for r in batch if r["kind"]=="window"]
        final=[r for r in batch if r["kind"]=="snapshot" and r["point"]==128]
        print(w,"tokens",sum(r["tokens"] for r in windows),"active",[r["active"] for r in final],
              "authored",[r["summaries"] for r in final],"redirects",[len(r["redirects"]) for r in final])
        trials=[r for r in batch if r["kind"]=="trial"]
        for a in sorted(set(r["arm"] for r in trials)):
            for m in MODELS:
                group=[r for r in trials if r["arm"]==a and r["model"]==m]
                print(a,m,sum(r["correct"] for r in group),len(group),
                      round(sum(r["tokens"] for r in group)/len(group)),
                      Counter(r["case"] for r in group if not r["correct"]))
        if windows:
            index={(r["seed"],r["point"],r["model"],r["case"]):r for r in trials if r["arm"]=="retained"}
            diff=Counter(int(r["correct"])-int(index[r["seed"],r["point"],r["model"],r["case"]]["correct"])
                         for r in trials if r["arm"]=="forget")
            print("paired changes",diff)


if __name__=="__main__":
    all_rows=[]
    for name in sorted(sys.argv[1:]):
        path=Path(name)
        items=[json.loads(line) for line in path.read_text().splitlines()]
        page=render(path,items)
        print(path.name,list(audit(items)))
        if items[0]["worker"]!="none":
            destination=path.with_suffix(".md")
            if destination.exists() and destination.read_text()!=page:
                raise ValueError("Published graph differs from evidence")
            destination.write_text(page)
        all_rows.extend(items)
    summary(all_rows)
