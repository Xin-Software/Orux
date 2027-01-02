"""Exercise graph mutation through a real Host, including restarts between operations."""
from contextlib import closing
import json
from pathlib import Path
import sqlite3
import tempfile

from evolution_host import Evolution, ROLE, call, drain, exchange, service


def inspect(state, sql, args=()):
    with closing(sqlite3.connect(state/"orux.db")) as db, db:
        return db.execute(sql,args).fetchall()


def age(state):
    # Simulate 40 days on a disposable fixture without altering the operational clock.
    sql = """UPDATE graph_versions SET data=json_set(data,
        '$.Created',json_extract(data,'$.Created')-3456000,
        '$.Updated',json_extract(data,'$.Updated')-3456000)"""
    inspect(state,sql)
    inspect(state,"UPDATE graph_nodes SET created=created-3456000")


class Writer(Evolution):
    def run(self, request):
        if self.phase!="discovery":
            return super().run(request)
        self.usage.append({})
        messages = request["messages"]
        system = " ".join(m["content"] for m in messages if m["role"] == "system")
        assert ROLE not in system and "Do not perform operational work" in system
        evidence = json.loads(next(m["content"] for m in messages if m["role"] == "user"))
        assert not {"guidance","knowledge","eligibleForReplacement"}.intersection(evidence)
        assert isinstance(evidence["memories"], list)
        names={t["function"]["name"] for t in request.get("tools",[])}
        assert {"encode","recall"} <= names and "remember" not in names,names
        results=[json.loads(json.loads(m["content"])["value"])
                 for m in request["messages"] if m["role"]=="tool"]
        def write(**kwargs):
            data=dict(title="Larch",description="Deployment history",content="Larch pool 8123")
            data.update(kwargs.pop("extra",{}))
            return call("encode", name="orux.memory",version=1,payload=data,**kwargs)
        n=len(results)
        if self.point==8:
            if n==0:
                return write(sources=["m1"],extra=dict(replace=["m1"]))
            assert results[0]["error"]=="retention_protected", results
            if n==1:
                action=write(sources=["m1"],extra=dict(links=[dict(id="m2",description="test")]))
            elif n==2:
                assert results[-1]["persisted"],results
                self.doc=results[-1]["id"]
                self.long_content = "Larch " * 3000 + "TailMarker"
                action=write(sources=["m1"],extra=dict(title="Old summary", content=self.long_content))
            else:
                assert results[-1]["persisted"],results
                self.duplicate=results[-1]["id"]
                assert (self.doc, self.duplicate) == ("m9", "m10")
                return dict(role="assistant",content="Done")
        else:
            recent = evidence["window"][0]["id"]
            assert recent == "m11"
            if n==0:
                return call("recall",query="open:"+self.doc)
            assert results[0]["documents"][0]["links"][0]["id"]=="m2",results
            if n==1:
                action=write(sources=[recent],id=self.doc,expectedRevision=9)
            elif n==2:
                assert results[-1]["error"]=="graph_conflict",results
                action=call("recall",query="open:m1")
            elif n==3:
                action=write(sources=["m1",recent],id=self.doc,expectedRevision=1,
                             extra=dict(replace=["m1"]))
            elif n==4:
                assert results[-1]["error"]=="retention_protected",results
                action=call("recall",query="open:"+self.duplicate)
            elif n==5:
                assert results[-1]["documents"][0]["content"] == self.long_content
                action=write(sources=["m1",recent],id=self.doc,expectedRevision=1,
                             extra=dict(replace=[self.duplicate]))
            else:
                assert results[-1].get("revision")==2,results
                return dict(role="assistant",content="Done")
        action["tool_calls"][0]["id"]+=str(n)
        return action


def check(root):
    meter=Writer(False)
    state=root/"state"
    def host(fresh=False):
        return service(root,"host",meter,fresh,template=None,role=ROLE,window=32768,
                       experience_bytes=512,discovery_window=8,memory="combined",
                       index_policy="unified")
    for point in (8,16):
        meter.point=point
        meter.begin("script","foreground")
        with host(point==8) as (api,work):
            if point==8:
                api("brain/discovery-install",intake="automatic",hourly=1000)
            for i in range(point-8,point):
                meter.begin("script","foreground")
                exchange(api,work,meter,f"train-{i}","project",f"Larch change {i} pool 8123")
        history = json.loads(meter.rounds[0])
        assert sum(m.get("role") == "assistant" for m in history) == point - 1
        assert not meter.error
        nodes=inspect(state,"SELECT id FROM graph_nodes")
        assert len(nodes)==point+2*(point>8),nodes
        meter.begin("script","discovery")
        with host() as (api,_):
            drain(api,meter)
            meter.check()
        if point==8:
            age(state)
    assert inspect(state,"SELECT redirect FROM graph_nodes WHERE id='m1'")==[(None,)]
    assert inspect(state,"SELECT redirect FROM graph_nodes WHERE id=?",(meter.duplicate,))==[(meter.doc,)]
    meter.begin("script","foreground")
    meter.query="search:Larch"
    with host() as (api,work):
        exchange(api,work,meter,"ask","fresh","Larch")
    assert meter.reads,meter.retrieved
    assert inspect(state,"SELECT revision FROM graph_versions WHERE id=?",(meter.duplicate,))==[(1,)]
    inspect(state,"UPDATE graph_nodes SET retired=retired-2073600 WHERE id=?",(meter.duplicate,))
    meter.begin("script","foreground")
    with host() as (api,work):
        exchange(api,work,meter,"cleanup","new","Larch")
    assert not inspect(state,"SELECT revision FROM graph_versions WHERE id=?",(meter.duplicate,))
    assert not inspect(state,"PRAGMA foreign_key_check")
    inspect(state,"INSERT INTO dialogue_exclusions VALUES('train-0')")
    meter.begin("script","foreground")
    meter.query="search:Larch"
    with host() as (api,work):
        exchange(api,work,meter,"hidden","private","Recall")
    assert meter.doc not in meter.reads


if __name__=="__main__":
    with tempfile.TemporaryDirectory() as folder:
        check(Path(folder))
