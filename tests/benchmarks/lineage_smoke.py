"""Verify source admission, revision order and preview boundaries through native tools."""
import json
from pathlib import Path
import tempfile

from evolution_host import Evolution, ROLE, call, drain, exchange, records, service


class Writer(Evolution):
    def run(self, request):
        if self.phase != "discovery":
            return super().run(request)
        self.usage.append({})
        results = [json.loads(json.loads(m["content"])["value"])
                   for m in request["messages"] if m["role"]=="tool"]
        args = dict(name="orux.overview",version=1,
                    payload=dict(title="Larch",description="Update",content="Hidden body"))
        if self.point == 8:
            if not results:
                return call("encode", **args)
            assert results[0]["error"]=="invalid_evidence",results
            if len(results)==1:
                action = call("encode", **args, sources=["experience:1","experience:2"])
                action["tool_calls"][0]["id"] += "_retry"
                return action
            assert results[-1]["persisted"],results
            self.doc = results[-1]["id"]
        else:
            if not results:
                return call("recall",query="open:"+self.doc)
            if len(results)==1:
                return call("encode", **args, id=self.doc, expectedRevision=1,
                            sources=["experience:1","experience:9"])
            assert results[1]["error"]=="evidence_unavailable",results
            if len(results)==2:
                action = call("recall",query="open:experience:1")
            elif len(results)==3:
                args["payload"]["content"] = "Revised hidden body"
                action = call("encode", **args, id=self.doc, expectedRevision=1,
                              sources=["experience:1","experience:9"])
            else:
                assert results[-1]["persisted"],results
                return dict(role="assistant",content="Done")
            action["tool_calls"][0]["id"] += "_retry"
            return action
        return dict(role="assistant",content="Done")


def check(root):
    meter = Writer(False)
    def host(fresh=False, policy="lineage"):
        return service(root, "host", meter, fresh, template=None, role=ROLE, window=32768,
                       experience_bytes=16384, discovery_window=8, memory="combined",
                       index_policy=policy)
    for point in (8,16):
        meter.point = point
        meter.begin("script","foreground")
        with host(point==8) as (api,work):
            if point==8:
                api("brain/discovery-install",intake="automatic",hourly=1000)
            for i in range(point-8,point):
                meter.begin("script","foreground")
                exchange(api,work,meter,f"train-{i}","team",f"Larch change {i}")
        meter.begin("script","discovery")
        with host() as (api,_):
            drain(api,meter)
            meter.check()
    first,second = records(root/"state")
    assert first["sources"]==["train-0","train-1"]
    assert second["sources"]==["train-1","train-0","train-8"],second
    for i,query in enumerate(("search:Larch","open:"+meter.doc)):
        meter.begin("script","foreground")
        meter.query = query
        with host(policy="preview") as (api,work):
            exchange(api,work,meter,f"ask-{i}",f"fresh-{i}","Check Larch")
        assert meter.doc in meter.reads
        assert meter.report.previews==1-i
        assert ("Revised hidden body" in meter.retrieved[0][1])==bool(i)


if __name__=="__main__":
    with tempfile.TemporaryDirectory() as folder:
        check(Path(folder))
