"""Check graph access, prompt receipts, explicit retention and redirects across Host restarts."""
import json
from pathlib import Path
import tempfile
import time

from unified_smoke import Writer, age, call, drain, exchange, inspect, service, ROLE
from workflow_invocation import publish


class TestReader(Writer):
    script = None

    def run(self,request):
        if not self.script:
            return super().run(request)
        self.usage.append({})
        last = request["messages"][-1]
        if last["role"]=="user":
            view = json.loads(last["content"])
            self.views.append(view)
            assert view["stage"]=="operator"
            self.results = []
        else:
            self.results.append(json.loads(json.loads(last["content"])["value"]))
        index = len(self.results)
        if index==len(self.script):
            return dict(role="assistant",content="OK")
        name,args = self.script[index]
        assert name in {t["function"]["name"] for t in request["tools"]}
        action = call(name,**args)
        action["tool_calls"][0]["id"] += str(index)
        return action


def check(root):
    state = root/"state"
    meter = TestReader(False)

    def ask(event,text,script=None,fresh=False):
        meter.begin("script","foreground")
        meter.script = script
        with service(root,"host",meter,fresh,template=None,role=ROLE,window=32768,
                     index_policy="native-graph") as (api,work):
            if fresh:
                # Only this custom coordinator needs to write a protected finding.
                version = publish(api, api("brain/template", capability="remember"))["basis"]
                design = api("brain/template")
                draft = api("workflow/manage/get", id=design["id"])["draft"]
                reason = next(row for row in design["rows"] if row["id"] == "reason")
                reason["tools"].append(f"workflow:remember@{version}")
                custom = publish(api, design, draft["revision"])["basis"]
                api("brain/activate", workflow=design["id"], version=custom)
            assert exchange(api,work,meter,event,event,text)=="OK"
        return meter.results if script else None

    def read(*ids,**kwargs):
        return "read_memory",dict(ids=list(ids),**kwargs)

    def search(query,**kwargs):
        return "search_memory",dict(query=query,**kwargs)

    for i in range(5):
        ask(f"seed-{i}",f"Aspen historical installation {i}",fresh=i==0)
    data = ask("use","Aspen",[
        read("m1"),search("emptyunmatched"),search("Aspen"),search("Aspen",cursor=3),
        read("m1","m2"),read("m1"),read("m1",refresh=True),
        ("remember",dict(finding="Use Canary",scope="Delivery",uncertainty="Confirmed",sources=["m1"]))])
    assert data[0].get("error")=="use_known_memory_ids",data
    assert data[1]["cards"]==[] and data[2]["nextCursor"]==3 and len(data[3]["cards"])==2
    assert len(data[4]["documents"])==2 and data[5]["alreadyInContext"]==["m1"],data
    assert data[6]["documents"][0]["id"]=="m1" and data[7]["persisted"]
    saved = data[7]["id"]
    assert inspect(state,"SELECT count(*) FROM graph_access WHERE method='search_memory' AND matches=0")==[(1,)]
    assert inspect(state,"SELECT count(*) FROM graph_edges WHERE kind='consultation'")==[(2,)]
    assert inspect(state,"SELECT json_extract(data,'$.Protected') FROM graph_versions WHERE id=?",(saved,))==[(1,)]
    data = ask("direction","Delivery",[search("Delivery"),read(saved),read("m1")])[1:]
    assert data[0]["documents"][0]["links"][0]["direction"]=="out"
    links = data[1]["documents"][0]["links"]
    assert {e["kind"] for e in links if e["direction"]=="in"}=={"provenance","consultation"}
    inspect(state,"INSERT INTO dialogue_exclusions VALUES('seed-0')")
    data = ask("hidden","Canary",[search("Canary"),read(saved)])
    assert not data[0]["cards"] and "error" in data[1],data
    assert not inspect(state,"PRAGMA foreign_key_check")


def maintenance(root):
    # Exercise the existing window writer on native storage and reopen between transactions.
    meter = Writer(False)
    state = root/"state"

    def host(fresh=False):
        return service(root,"host",meter,fresh,template=None,role=ROLE,window=32768,
                       index_policy="native-graph")

    for point in (8,16):
        meter.point = point
        meter.begin("script","foreground")
        with host(point==8) as (api,work):
            if point==8:
                api("brain/discovery-install",intake="automatic",hourly=1000)
            for i in range(point-8,point):
                meter.begin("script","foreground")
                assert exchange(api,work,meter,f"train-{i}","project",f"Larch change {i} pool 8123")=="OK"
        meter.begin("script","discovery")
        with host() as (api,_):
            drain(api,meter)
            meter.check()
        if point==8:
            assert inspect(state,"SELECT target FROM graph_edges WHERE kind='semantic'")==[("m2",)]
            age(state)
    assert inspect(state,"SELECT redirect FROM graph_nodes WHERE id='m1'")==[(meter.doc,)]
    assert inspect(state,"SELECT revision FROM graph_nodes WHERE id=?",(meter.doc,))==[(2,)]
    assert not inspect(state,"SELECT 1 FROM graph_edges WHERE source='m1' OR target='m1'")
    assert not inspect(state,"SELECT 1 FROM graph_edges WHERE kind='semantic'")
    assert not inspect(state,"PRAGMA foreign_key_check")


def retention(root):
    meter = Writer(False)
    meter.begin("script","foreground")
    with service(root,"host",meter,True,template=None,role=ROLE,window=32768,
                 index_policy="native-graph") as (api,_):
        api("brain/send",eventId="pin",conversationId="work",text="Save this.",remember=True)
        for _ in range(600):
            receipt, = api("brain/history",eventId="pin",conversationId="work")
            if receipt["state"]=="handled":
                break
            time.sleep(.05)
        meter.check()
    assert inspect(root/"state","SELECT json_extract(data,'$.Protected') FROM graph_versions")==[(1,)]


if __name__=="__main__":
    with tempfile.TemporaryDirectory() as folder:
        check(Path(folder))
    with tempfile.TemporaryDirectory() as folder:
        maintenance(Path(folder))
    with tempfile.TemporaryDirectory() as folder:
        retention(Path(folder))
