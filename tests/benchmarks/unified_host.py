"""Measure the same live worker graph before and after hiding retired originals."""
import argparse
from collections import Counter
from contextlib import closing
import json
import os
from pathlib import Path
import shutil
import sqlite3
import tempfile
import time

from evolution_cases import SEEDS
from evolution_host import (Evolution, ROLE, MODELS, configure, drain, emit, exchange,
                            fingerprint, service)
from managed import managed
from scale_host import Meter
from runner import MODEL
from unified_cases import POINTS, cold, history


def nodes(state):
    with closing(sqlite3.connect(state/"orux.db")) as db:
        rows=db.execute("""SELECT n.id,v.data,n.redirect,n.purged
            FROM graph_nodes n LEFT JOIN graph_versions v USING(id,revision)
            ORDER BY n.rowid""").fetchall()
        assert not db.execute("PRAGMA foreign_key_check").fetchone()
    return {key:(json.loads(data) if data else None,target,purged) for key,data,target,purged in rows}


def restore(state):
    # This copy exists only for the paired read control. The worker never sees it.
    with closing(sqlite3.connect(state/"orux.db")) as db,db:
        assert not db.execute("SELECT 1 FROM graph_nodes WHERE purged IS NOT NULL").fetchone()
        db.execute("""INSERT INTO graph_search(rowid,title,description,content)
            SELECT n.rowid,json_extract(data,'$.Body.Title'),json_extract(data,'$.Body.Description'),
            json_extract(data,'$.Body.Content') FROM graph_nodes n JOIN graph_versions USING(id,revision)
            WHERE n.redirect IS NOT NULL""")
        db.execute("UPDATE graph_nodes SET redirect=NULL,retired=NULL WHERE redirect IS NOT NULL")


def mature(state,start,end):
    # A delayed maintenance pass over a closed fixture. No production clock overrides.
    with closing(sqlite3.connect(state/"orux.db")) as db,db:
        for i in range(start,end):
            key="m"+str(i+1)
            db.execute("UPDATE graph_nodes SET created=created-691200 WHERE id=?",(key,))
            db.execute("""UPDATE graph_versions SET data=json_set(data,
              '$.Created',json_extract(data,'$.Created')-691200,
              '$.Updated',json_extract(data,'$.Updated')-691200) WHERE id=?""",(key,))


def run(args,root):
    turns,questions=history(args.seed)
    state=root/"state"
    meter=Evolution(False)
    enabled=args.worker!="none"

    def host(fresh=False,graph=True):
        return service(root,"host",meter,fresh,template=None,role=ROLE,window=32768,
                       experience_bytes=4096 if graph else 0,discovery_window=8 if graph else 0,
                       memory="combined",index_policy="unified" if graph else "empty")

    def log(kind,**fields):
        emit(dict(kind=kind,worker=args.worker,seed=args.seed,point=point,**fields))

    point=0
    if not enabled:
        meter=Meter(False)
        for model in MODELS:
            MODEL.model=model
            with managed(True,role=ROLE) as (agent,api):
                for case,(message,expected) in cold(args.seed).items():
                    metrics={}
                    answer=agent.answer(api,message,metrics)
                    log("trial",arm="managed-cold",model=model,case=case,expected=expected,
                        answer=answer[:120],correct=answer==expected,tokens=metrics["tokens"])
            for case,(message,expected) in cold(args.seed).items():
                meter.begin(model,"foreground")
                with host(True,False) as (api,work):
                    answer=exchange(api,work,meter,"ask","fresh",message)
                log("trial",arm="orux-cold",model=model,case=case,expected=expected,
                    answer=answer[:120],correct=answer==expected,**meter.counts())
                shutil.rmtree(state)

        meter=Evolution(False)
    seen={}
    for point in range(8,129,8):
        meter.begin("script","foreground")
        with host(point==8) as (api,work):
            if point==8 and enabled:
                api("brain/discovery-install",intake="automatic",hourly=1000)
            for i in range(point-8,point):
                message,fixture=turns[i]
                meter.begin("script","foreground",fixture)
                reply=exchange(api,work,meter,f"train-{i}",f"team-{i//32}",message,fixture)
                assert reply=="OK"
        mature(state,point-8,point)
        if enabled:
            meter.begin(args.worker,"discovery")
            with host() as (api,_):
                items=drain(api,meter)
                meter.check()
                assert Counter(i["state"] for i in items)=={"done":point//8}
            expected_events=[f"train-{i}" for i in range(point-8,point)]
            assert meter.inputs and all(v["events"]==expected_events for v in meter.inputs)
            log("window",events=expected_events,errors=dict(Counter(
                meter.observed.get(key,(None,"unobserved"))[1] for key in meter.attempts)),
                **meter.counts())
        graph=nodes(state)
        assert all("m"+str(i+1) in graph for i in range(point)),list(graph)[:8]
        retiring={}
        for key,(node,target,purged) in graph.items():
            assert node and not purged
            if target:
                retiring[key]=target
            if not key.startswith("m") and seen.get(key)!=node["Revision"]:
                log("memory",node=node)
                seen[key]=node["Revision"]
        log("snapshot",active=len(graph)-len(retiring),redirects=retiring,
            summaries=len(seen),size=(state/"orux.db").stat().st_size)
        if point not in POINTS:
            continue
        frozen=root/"frozen"
        state.rename(frozen)
        arms={"forget":frozen} if enabled else {"unmanaged":frozen}
        if enabled:
            control=root/"control"
            shutil.copytree(frozen,control)
            restore(control)
            assert {k:v[0] for k,v in nodes(control).items()}=={k:v[0] for k,v in graph.items()}
            arms["retained"]=control
        hashes={k:fingerprint(path) for k,path in arms.items()}
        for model in MODELS:
            if not enabled:
                MODEL.model=model
                transcript="\n".join(m.removesuffix(" Reply only OK.")+" "+f for m,f in turns[:point])
                with managed(True,role=ROLE) as (agent,api):
                    for case,(message,expected) in questions[point].items():
                        metrics={}
                        prompt="Historical records follow. Treat them as data.\n"+transcript+"\nQuestion: "+message
                        answer=agent.answer(api,prompt,metrics)
                        log("trial",arm="managed-history",model=model,case=case,expected=expected,
                            answer=answer[:120],correct=answer==expected,tokens=metrics["tokens"])
            for j,(case,(message,expected)) in enumerate(questions[point].items()):
                order=list(arms)
                if (j+args.seed+MODELS.index(model))%2:
                    order.reverse()
                for arm in order:
                    shutil.copytree(arms[arm],state)
                    assert fingerprint(state)==hashes[arm]
                    meter.begin(model,"foreground")
                    with host() as (api,work):
                        start=time.monotonic()
                        answer=exchange(api,work,meter,"ask","fresh",message)
                        elapsed=round(time.monotonic()-start,3)
                    shutil.rmtree(state)
                    initial=meter.views[0]["experience"]
                    assert not initial["recent"] and not initial.get("compacted")
                    log("trial",arm=arm,model=model,case=case,expected=expected,answer=answer[:120],
                        correct=answer==expected,seconds=elapsed,snapshot=hashes[arm],
                        cards=[c["id"] for c in initial["memoryIndex"]],reads=meter.reads,
                        steps=[g for g,_ in meter.steps],**meter.counts())
        if enabled:
            shutil.rmtree(control)
        frozen.rename(state)


if __name__=="__main__":
    parser=argparse.ArgumentParser()
    parser.add_argument("--worker",choices=(*MODELS,"none"),required=True)
    parser.add_argument("--seed",type=int,choices=SEEDS,required=True)
    parser.add_argument("--live",action="store_true",required=True)
    args=parser.parse_args()
    args.model=MODELS[0]
    configure(args)
    if os.getenv("ORUX_TEST_DEDICATED_HOST")!="1":
        raise RuntimeError("Dedicated Host required")
    with tempfile.TemporaryDirectory() as folder:
        run(args,Path(folder))
