"""Rehydrate the visible 3.15 graph. Intervene only on foreground starters at the test relay."""
from contextlib import closing
import json
import os
from pathlib import Path
import random
import shutil
import sqlite3
import tempfile
import time

from frozen_rank import ARMS, archive, cards, lexical, rankings, semantic, targets
from retrieval_host import pad
from unified_host import Evolution, MODELS, ROLE, emit, exchange, fingerprint, history, mature, nodes, service


def hydrate(state, authored, redirects, point, extra):
    if extra:
        pad(state,point+extra)
    with closing(sqlite3.connect(state/"orux.db")) as db, db:
        db.execute("PRAGMA foreign_keys=ON")
        additions = list(authored.values())
        for seq,msg in db.execute("""SELECT seq,message FROM dialogue_turns JOIN brain_inbox USING(event)
                                    WHERE seq>? ORDER BY seq""",(point,)):
            additions.append(dict(Id=f"m{seq}",Revision=1,Created=seq,Updated=seq,Protected=False,
                                  Sources=[seq],Body=dict(Title=msg,Description="OK",Content=msg,Links=None)))
        for n in additions:
            db.execute("INSERT INTO graph_nodes(id,revision,created) VALUES(?,?,?)",
                       (n["Id"],n["Revision"],n["Created"]))
            db.execute("INSERT INTO graph_versions VALUES(?,?,?)",(n["Id"],n["Revision"],json.dumps(n)))
        for k,v in redirects.items():
            assert db.execute("UPDATE graph_nodes SET redirect=?,retired=unixepoch() WHERE id=?",(v,k)).rowcount==1
        db.execute("DELETE FROM graph_search")
        db.execute("""INSERT INTO graph_search(rowid,title,description,content)
            SELECT n.rowid,json_extract(data,'$.Body.Title'),json_extract(data,'$.Body.Description'),
            json_extract(data,'$.Body.Content') FROM graph_nodes n JOIN graph_versions USING(id,revision)
            WHERE n.redirect IS NULL""")
    all_nodes = nodes(state)
    assert {k:v for k,(_,v,_) in all_nodes.items() if v}==redirects
    assert all(all_nodes[k][0]==n for k,n in authored.items())
    graph = {k:n for k,(n,v,_) in all_nodes.items() if not v}
    assert len(graph)==point+extra+len(authored)-len(redirects)
    return graph


class Reader(Evolution):
    replacement = None

    def run(self, request):
        if self.replacement is not None:
            for m in request["messages"]:
                if m["role"]!="user":
                    continue
                data = json.loads(m["content"])
                if data.get("stage")=="operator":
                    exp = data["experience"]
                    assert not exp["recent"] and not exp.get("compacted")
                    self.original = [c["id"] for c in exp["memoryIndex"]]
                    if self.arm!="native":
                        exp["memoryIndex"] = self.replacement
                        m["content"] = json.dumps(data,separators=(",",":"))
                    self.context = len(m["content"].encode())
        return super().run(request)


def run(root,worker,seed,point,live):
    turns,questions = history(seed)
    authored,redirects,old,digest = archive(worker,seed,point)
    state = root/"state"
    meter = Reader(False)

    def host(fresh=False):
        return service(root,"host",meter,fresh,template=None,role=ROLE,window=32768,
                       experience_bytes=4096,discovery_window=8,memory="combined",index_policy="unified")

    meter.begin("script","foreground")
    with host(True) as (api,work):
        for i,(message,fixture) in enumerate(turns[:point]):
            meter.begin("script","foreground",fixture)
            assert exchange(api,work,meter,f"train-{i}",f"team-{i//32}",message,fixture)=="OK"
    mature(state,0,point)
    base = root/"base"
    state.rename(base)
    for extra in ([0,512] if point==128 else [0]):
        shutil.copytree(base,state)
        graph = hydrate(state,authored,redirects,point,extra)
        dense,cost = semantic(graph,questions) if live else (dict.fromkeys(questions,list(graph)),0)
        ranks = {case:rankings(graph,redirects,lexical(state,q),dense[case]) for case,(q,_) in questions.items()}
        frozen = root/"frozen"
        state.rename(frozen)
        snapshot = fingerprint(frozen)
        common = dict(worker=worker,seed=seed,point=point,extra=extra,snapshot=snapshot)
        emit(dict(**common,kind="index",nodes=len(graph),archive=digest,embeddingTokens=cost,
                  changed=[case for case,r in ranks.items() if r["native"][:3]!=old[case]]))
        for case,(question,expected) in questions.items():
            keys = targets(point,case,redirects)
            orders = ranks[case]
            emit(dict(**common,kind="rank",case=case,targets=keys,
                      ranks={k:[v.index(t)+1 if t in v else None for t in keys] for k,v in orders.items()}))
            arms = list(ARMS) if not extra else ["native","expanded"]
            pairs = [(m,a) for m in MODELS for a in arms] if live else [("script","expanded")]
            random.Random(str((seed,worker,case,point,extra))).shuffle(pairs)
            for model,arm in pairs:
                shutil.copytree(frozen,state)
                assert fingerprint(state)==snapshot
                meter.begin(model,"foreground")
                meter.arm = arm
                order = keys if arm=="oracle" else orders["graph" if arm=="expanded" else arm]
                meter.replacement = cards(graph,redirects,order,arm)
                with host() as (api,work):
                    start = time.monotonic()
                    answer = exchange(api,work,meter,"ask","fresh",question)
                    elapsed = round(time.monotonic()-start,3)
                shutil.rmtree(state)
                shown = meter.views[0]["experience"]["memoryIndex"]
                assert meter.original==orders["native"][:3],(meter.original,orders["native"][:3])
                assert [c["id"] for c in shown]==[c["id"] for c in meter.replacement]
                offered = {e["id"] for c in shown for e in c.get("links",[])}
                emit(dict(**common,kind="trial",arm=arm,model=model,case=case,answer=answer[:120],
                          expected=expected,correct=answer==expected,seconds=elapsed,
                          cards=[c["id"] for c in shown],reads=meter.reads,contextBytes=meter.context,
                          cardBytes=len(json.dumps(shown).encode()),links=len(offered),
                          follows=sum(g=="links" or t in offered for g,t in meter.steps),
                          actions=[t for _,t in meter.steps],**meter.counts()))
        shutil.rmtree(frozen)


if __name__=="__main__":
    live = os.getenv("LIVE")=="1"
    if live:
        assert os.environ["ORUX_TEST_DEDICATED_HOST"]=="1" and os.environ["ORUX_TESTING_OPENAI_KEY"]
    with tempfile.TemporaryDirectory() as folder:
        run(Path(folder),os.getenv("WORKER","sol"),int(os.getenv("SEED","602")),int(os.getenv("POINT","128")),live)
