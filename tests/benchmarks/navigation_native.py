"""Reproduce 3.18 with native callable workflows and frozen SQLite relationship fixtures."""
from contextlib import closing
import json
import os
from pathlib import Path
import sqlite3
import tempfile

from navigation_host import Reader, run
from navigation import NAV
from investigation import GUIDE
from runner import MODEL, automatic_response, response_answer, response_inputs


class NativeReader(Reader):
    policy = "native-graph"

    def prepare(self,state,edges):
        # Apply each intervention to a private copy before Host opens it.
        with closing(sqlite3.connect(state/"orux.db")) as db, db:
            db.execute("PRAGMA foreign_keys=ON")
            db.execute("DELETE FROM graph_edges")
            kinds = {"source of summary":"provenance","consulted during work":"consultation"}
            db.executemany("INSERT INTO graph_edges VALUES(?,?,?,?)",
                           [(a,b,kinds.get(label,"semantic"),label) for a,b,label in edges])
            assert not db.execute("PRAGMA foreign_key_check").fetchone()
        self.pending = {}
        self.done = set()
        self.frontier = {}
        self.seen = set()
        self.trace = []
        self.session = self
        self.rejected = self.capped = False

    def result(self,msg,arm,adj):
        key = msg["tool_call_id"]
        try:
            data = json.loads(json.loads(msg["content"])["value"])
        except (ValueError,KeyError,TypeError):
            data = {"error":"workflow rejected call"}
        for doc in data.get("documents",[]):
            if arm=="outgoing":
                doc["links"] = [e for e in doc["links"] if e["direction"]=="out"]
            assert {e["id"]:(e["direction"],e["relationship"]) for e in doc["links"]}==adj[doc["id"]]
        if arm=="outgoing":
            msg["content"] = json.dumps(data)
        if key in self.done:
            return
        self.done.add(key)
        name,args = self.pending[key]
        if "error" in data:
            assert self.live, data
            self.trace.append(dict(op="invalid",ids=[],error=data["error"]))
        elif name=="search_memory":
            ids = [c["id"] for c in data["cards"]]
            self.known.update(ids)
            self.trace.append(dict(op="search",ids=ids,**args))
        else:
            ids = args["ids"]
            fresh = list(dict.fromkeys(k for k in ids if k not in self.seen))
            assert set(ids)<=self.known and set(fresh)<={d["id"] for d in data["documents"]}
            via = {k:self.frontier[k] for k in fresh if k in self.frontier}
            self.trace.append(dict(op="read",ids=ids,fresh=fresh,via=via))
            self.seen.update(fresh)
            for k in fresh:
                for target in adj[k]:
                    if target not in self.known:
                        self.frontier[target] = k
                    self.known.add(target)

    def run(self,request):
        if not self.study or self.study[0]=="pages":
            return super().run(request)
        arm,index,adj = self.study
        for m in request["messages"]:
            if m["role"]=="user":
                view = json.loads(m["content"])
                if view.get("stage")!="operator":
                    return super().run(request)
                exp = view["experience"]
                if not self.views:
                    assert not exp["recent"] and not exp.get("compacted")
                    self.cards = [c["id"] for c in exp["memoryIndex"]]
                    self.known = set(self.cards)
                    self.views.append(view)
                if arm=="only":
                    exp["navigation"] = GUIDE+"Read index IDs and follow relationships. You may make one broad initial search before reading."
                elif arm not in ("outgoing","both","free"):
                    exp["navigation"] = GUIDE+NAV
                exp["available"] = len(index.graph)
                m["content"] = json.dumps(view,separators=(",",":"))
            if m["role"]=="tool":
                self.result(m,arm,adj)
        offered = {"read_memory","search_memory"}
        if arm=="only" and self.trace:
            offered.remove("search_memory")
        inputs,tools = response_inputs(dict(request,tools=[t for t in request["tools"]
                                          if t["function"]["name"] in offered]))
        assert {t["name"] for t in tools}==offered, request["tools"]
        step = len(self.usage)
        if not self.live:
            self.usage.append({})
            if step==0:
                name,args = "read_memory",dict(ids=self.cards)
            elif step==1 and arm!="only":
                name,args = "search_memory",dict(query="Larch")
            else:
                return dict(role="assistant",content="OK")
            fn = dict(name=name,arguments=json.dumps(args))
            answer = dict(content="",tool_calls=[dict(type="function",id=f"probe{step}",function=fn)])
        else:
            body = dict(model=MODEL.model,input=inputs,store=False,reasoning=dict(effort="low"))
            if arm=="only" and step==0:
                body["parallel_tool_calls"] = False
            if step<6:
                body["tools"] = tools
            else:
                self.capped = True
            try:
                result = automatic_response(body)
            except RuntimeError as exc:
                if not str(exc).startswith("HTTP 400 invalid_prompt "):
                    raise
                self.rejected = True
                return dict(role="assistant",content="PROVIDER_REJECTED")
            self.usage.append(result["usage"])
            answer = response_answer(result["output"])
        for call in answer.get("tool_calls",[]):
            fn = call["function"]
            assert fn["name"] in offered
            self.tools.append(fn["name"])
            self.pending[call["id"]] = fn["name"],json.loads(fn["arguments"])
        return dict(role="assistant",**answer)


if __name__=="__main__":
    live = os.getenv("LIVE")=="1"
    if live:
        assert os.environ["ORUX_TEST_DEDICATED_HOST"]=="1" and os.environ["ORUX_TESTING_OPENAI_KEY"]
    with tempfile.TemporaryDirectory() as folder:
        run(Path(folder),os.getenv("WORKER","sol"),int(os.getenv("SEED","602")),
            int(os.getenv("POINT","64")),os.getenv("PHASE","B"),live,NativeReader)
