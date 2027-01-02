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
            self.views.append(dict(message=last["content"]))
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


def complete_exchange(root):
    meter = TestReader(False)
    state = root / "state"

    def host(fresh=False):
        return service(root, "host", meter, fresh, role=ROLE, window=32768)

    def verify(api, work, event):
        meter.begin("script", "foreground")
        meter.script = [("search_memory", dict(query="Zephyrmark")),
                        ("memory_tree", dict(id="m1", maxDepth=1)),
                        ("read_memory", dict(ids=["m1"]))]
        assert exchange(api, work, meter, event, event, "Inspect") == "OK"
        search, tree, page = meter.results
        assert [c["id"] for c in search["cards"]] == ["m1"], search
        expected = ["m1"] if event == "fresh" else ["m1", "m2"]
        assert [n["id"] for n in tree["nodes"]] == expected, tree
        if event == "upgraded":
            assert tree["nodes"][1]["kind"] == "consultation"
        doc, = page["documents"]
        assert doc["content"] == text + "\nOK\n[]" and doc["nextCursor"] is None, doc

    with host(True) as (api, work):
        meter.begin("script", "foreground")
        text = "Marigold " + "word " * 840 + "Zephyrmark"
        assert exchange(api, work, meter, "seed", "seed", text) == "OK"
        verify(api, work, "fresh")
    # Simulate a database from before complete source indexing.
    inspect(state, "UPDATE graph_search SET content=substr(content,1,4096)")
    original = "SELECT json_extract(data,'$.Body.Content') FROM graph_versions WHERE id='m1'"
    assert inspect(state, original) == [(text + "\nOK\n[]",)]
    inspect(state, """UPDATE graph_versions SET data=json_set(data,'$.Body.Content',
            substr(json_extract(data,'$.Body.Content'),1,4096)) WHERE id='m1'""")
    inspect(state, "DROP VIEW exchange_evidence")
    with host() as (api, work):
        verify(api, work, "upgraded")
    assert inspect(state, "SELECT revision FROM graph_nodes WHERE id='m1'") == [(1,)]


def legacy_ids(root):
    state = root / "state"
    meter = TestReader(False)
    meter.begin("script", "foreground")
    with service(root, "host", meter, True, role=ROLE, window=32768) as (api, work):
        assert exchange(api, work, meter, "seed", "seed", "Original") == "OK"
    # Older installations assigned GUIDs to summaries. Preserve both IDs and relationships.
    legacy = "1d8bb70204134a5bae6c32231fae37e1"
    inspect(state, "INSERT INTO graph_nodes(id,revision,created) VALUES(?,1,1)", (legacy,))
    inspect(state, """INSERT INTO graph_versions SELECT ?,1,
        json_set(data,'$.Id',?,'$.Body.Content','Legacy summary')
        FROM graph_versions WHERE id='m1'""", (legacy, legacy))
    inspect(state, "INSERT INTO graph_edges VALUES(?,'m1','provenance','source')", (legacy,))
    meter.begin("script", "foreground")
    meter.script = [("search_memory", dict(query="Original")),
                    ("read_memory", dict(ids=["m1"])), ("read_memory", dict(ids=[legacy]))]
    with service(root, "host", meter, False, role=ROLE, window=32768) as (api, work):
        assert exchange(api, work, meter, "check", "other", "Inspect") == "OK"
    assert meter.results[1]["documents"][0]["links"][0]["id"] == legacy
    assert meter.results[2]["documents"][0]["content"] == "Legacy summary"
    assert inspect(state, "SELECT id FROM graph_nodes ORDER BY rowid") == [("m1",), (legacy,), ("m2",)]


def search_syntax(root):
    meter = TestReader(False)
    with service(root, "host", meter, True, role=ROLE, window=32768) as (api, work):
        for i, text in enumerate(("Ibis release ring A", "Ibis deployment B",
                                  "Finch release ring C", "Finch worker pool code D",
                                  "Ibis ring for release E")):
            meter.begin("script", "foreground")
            assert exchange(api, work, meter, f"seed-{i}", "seed", text) == "OK"

        def search(event, queries):
            meter.begin("script", "foreground")
            meter.script = [("search_memory", dict(query=q)) for q in queries]
            assert exchange(api, work, meter, event, event, "Check records") == "OK"
            return meter.results

        def ids(page):
            return {card["id"] for card in page["cards"]}

        pages = search("group", ['Ibis AND ("release ring" OR deploy*)',
                                 'Vireo AND (project OR code)', 'Ibis ring',
                                 '(Ibis OR Finch) AND "release ring" NOT deployment'])
        assert [ids(p) for p in pages] == [{"m1", "m2"}, set(), {"m1", "m5"}, {"m1", "m3"}], pages
        pages = search("fields", ['title:NEAR(Ibis ring, 1)', 'description:Ibis',
                                  'title:"ring A"', 'title:"ring for release"'])
        assert [ids(p) for p in pages] == [{"m1", "m5"}, set(), {"m1"}, {"m5"}], pages
        pages = search("recover", ['Ibis AND (', '"unterminated', 'missing:Ibis',
                                   'NEAR(Ibis, abc)', 'Ibis; DROP TABLE graph_nodes',
                                   'Ibis AND deployment'])
        assert all(p.get("error") == "invalid_fts5_query" and p["hint"] for p in pages[:-1]), pages
        assert ids(pages[-1]) == {"m2"}
        pages = search("limits", ['(' * 17 + 'Ibis' + ')' * 17, 'Ibis\\x00Finch', '   ',
                                  'Ibis AND ("ring (A)" OR deployment)'])
        assert all(p.get("error") == "invalid_fts5_query" for p in pages[:-1]), pages
        assert ids(pages[-1]) == {"m1", "m2"}


def tree(root):
    state = root / "state"
    meter = TestReader(False)

    def view(depth):
        return "memory_tree", dict(id="m1", maxDepth=depth)

    def ask(event, script):
        meter.begin("script", "foreground")
        meter.script = script
        with service(root, "host", meter, False, role=ROLE, window=32768) as (api, work):
            assert exchange(api, work, meter, event, event, "Inspect links") == "OK"
        return meter.results

    with service(root, "host", meter, True, role=ROLE, window=32768) as (api, work):
        for i in range(1, 19):
            meter.begin("script", "foreground")
            text = "Larch" if i == 1 else f"Record {i}"
            assert exchange(api, work, meter, f"seed-{i}", "seed", text) == "OK"

    # Two paths to m4, a cycle, and a hidden branch.
    inspect(state, """INSERT INTO graph_edges VALUES
        ('m1','m2','semantic','uses'),('m3','m1','consultation','consulted'),
        ('m2','m4','semantic','uses'),('m3','m4','semantic','uses'),
        ('m4','m5','semantic','uses'),('m1','m6','semantic','hidden')""")
    inspect(state, "INSERT INTO dialogue_exclusions VALUES('seed-6')")
    search = "search_memory", dict(query="Larch")
    unknown, _, zero, one, two, full, read = ask("walk", [
        view(1), search, view(0), view(1), view(2), view(4), ("read_memory", dict(ids=["m4"]))])
    assert unknown["error"] == "use_known_memory_ids"
    assert [n["id"] for n in zero["nodes"]] == ["m1"]
    assert [n["id"] for n in one["nodes"]] == ["m1", "m2", "m3"]
    assert [n["direction"] for n in one["nodes"][1:]] == ["out", "in"]
    assert one["nodes"][1]["relationship"] == "uses"
    assert [n["id"] for n in two["nodes"]] == ["m1", "m2", "m3", "m4"]
    assert two["nodes"][-1]["parentId"] == "m2" and two["nodes"][-1]["depth"] == 2
    assert [n["id"] for n in full["nodes"]] == ["m1", "m2", "m3", "m4", "m5"]
    assert full["nextCursor"] is None
    assert all(n["title"] and "description" in n and "content" not in n for n in full["nodes"])
    assert read["documents"][0]["id"] == "m4"
    assert inspect(state, "SELECT id FROM graph_reads") == [("m4",)]
    continuation = "memory_tree", dict(id="m1", maxDepth=2, cursor=3)
    _, branch, parent = ask("continue", [search, continuation, ("read_memory", dict(ids=["m2"]))])
    assert branch["nodes"][0]["parentId"] == "m2"
    assert parent["documents"][0]["id"] == "m2"
    inspect(state, """INSERT OR IGNORE INTO graph_edges
        SELECT 'm1', id, 'semantic', 'related' FROM graph_nodes WHERE id <> 'm1'""")
    _, wide = ask("wide", [search, view(1)])
    assert len(wide["nodes"]) == 19 and wide["nextCursor"] is None
    assert "m6" not in {node["id"] for node in wide["nodes"]}

    # Cross both a SQLite neighbour page and the tool byte budget.
    inspect(state, """WITH RECURSIVE n(i) AS (VALUES(1) UNION ALL SELECT i+1 FROM n WHERE i<72)
        INSERT INTO graph_nodes(id,revision,created) SELECT 'branch-'||i,1,1 FROM n""")
    inspect(state, """INSERT INTO graph_versions
        SELECT n.id,1,json_set(v.data,'$.Id',n.id,'$.Body.Description',?)
        FROM graph_nodes n JOIN graph_versions v ON v.id='m2' WHERE n.id LIKE 'branch-%'""",
        ("detail " * 73,))
    inspect(state, """INSERT INTO graph_edges SELECT 'm1',id,'semantic',?
        FROM graph_nodes WHERE id LIKE 'branch-%'""", ("related " * 29,))
    _, first = ask("page-one", [search, view(1)])
    assert first["nextCursor"] == len(first["nodes"])
    more = "memory_tree", dict(id="m1", maxDepth=1, cursor=first["nextCursor"])
    _, last = ask("page-two", [search, more])
    nodes = first["nodes"] + last["nodes"]
    assert last["nextCursor"] is None and len(nodes) == 91
    assert len({n["id"] for n in nodes}) == len(nodes)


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
    assert inspect(state,"SELECT redirect FROM graph_nodes WHERE id='m1'")==[(None,)]
    assert inspect(state,"SELECT redirect FROM graph_nodes WHERE id=?",(meter.duplicate,))==[(meter.doc,)]
    assert inspect(state,"SELECT revision FROM graph_nodes WHERE id=?",(meter.doc,))==[(2,)]
    assert inspect(state,"SELECT id FROM graph_nodes ORDER BY rowid")==[(f"m{i}",) for i in range(1,19)]
    assert inspect(state,"SELECT seq FROM dialogue_turns ORDER BY seq")==[
        (i,) for i in range(1,19) if i not in (9,10)]
    assert not inspect(state,"SELECT 1 FROM graph_edges WHERE source=? OR target=?",
                       (meter.duplicate,meter.duplicate))
    assert set(inspect(state,"SELECT target FROM graph_edges WHERE source=? AND kind='provenance'",
                       (meter.doc,)))=={("m1",),("m11",)}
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
        legacy_ids(Path(folder))
    with tempfile.TemporaryDirectory() as folder:
        complete_exchange(Path(folder))
    with tempfile.TemporaryDirectory() as folder:
        search_syntax(Path(folder))
    with tempfile.TemporaryDirectory() as folder:
        check(Path(folder))
    with tempfile.TemporaryDirectory() as folder:
        tree(Path(folder))
    with tempfile.TemporaryDirectory() as folder:
        maintenance(Path(folder))
    with tempfile.TemporaryDirectory() as folder:
        retention(Path(folder))
