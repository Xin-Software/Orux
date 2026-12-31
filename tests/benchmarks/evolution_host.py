"""Follow native Discovery through handovers. Run each probe on a private closed-state copy."""
import argparse
from collections import Counter
from contextlib import closing
from hashlib import sha256
import json
import os
from pathlib import Path
import shutil
import sqlite3
import tempfile
import time

from lineage_metrics import Retrieval
from evolution_cases import CHECKPOINTS, SEEDS, scenario
from reference_host import (MODELS, ROLE, References, call, configure, drain, emit, exchange,
                            fingerprint, service)


def records(state):
    with closing(sqlite3.connect(state / "orux.db")) as db:
        rows = db.execute("""
            SELECT v.id,v.revision,d.name,v.payload,v.links,l.evidence
            FROM document_versions v JOIN learned_documents l USING(id,revision)
            JOIN documents d ON d.id=v.id ORDER BY v.rowid
        """).fetchall()
    return [dict(id=key, revision=rev, name=name, payload=json.loads(payload),
                 links=[dict(id=e["Id"], kind=e["Kind"]) for e in json.loads(links)],
                 sources=json.loads(sources)) for key,rev,name,payload,links,sources in rows]


def contents(rows):
    values = [{k:v for k,v in row.items() if k != "links"} for row in rows]
    return sha256(json.dumps(values,sort_keys=True).encode()).hexdigest()


def without_edges(copy, original):
    # Only mutate a disposable probe database. Both native traversal paths must agree.
    with closing(sqlite3.connect(copy / "orux.db")) as db, db:
        db.execute("PRAGMA foreign_keys=ON")
        db.execute("DELETE FROM document_edges")
        db.execute("UPDATE document_versions SET links='[]' WHERE links!='[]'")
        assert not db.execute("PRAGMA foreign_key_check").fetchone()
        assert not db.execute("SELECT 1 FROM document_edges").fetchone()
    result = records(copy)
    assert contents(result) == contents(original) and not any(r["links"] for r in result)


class Evolution(References):
    def begin(self, model, phase, fixture=""):
        super().begin(model, phase, fixture)
        self.inputs = []
        self.offered = set()
        self.reads = []
        self.report = Retrieval()

    def observe(self, data):
        self.report.add(data)
        super().observe(data)
        self.reads.extend(d["id"] for d in data.get("documents") or [])

    def run(self, request):
        if self.phase == "discovery":
            self.offered.update(t["function"]["name"] for t in request.get("tools", [])
                                if t["function"]["name"] in ("recall","remember","encode","consolidate"))
            last = request["messages"][-1]
            if last["role"] == "user":
                view = json.loads(last["content"])
                self.inputs.append(dict(events=[e["eventId"] for e in view["window"]],
                                        starters=[c["id"] for c in view["knowledge"]],
                                        retrieval=view.get("retrieval")))
            if not self.live:
                # Two native writes test both the source and target of a reference.
                self.usage.append({})
                if last["role"] == "tool":
                    value = json.loads(json.loads(last["content"])["value"])
                    if "documents" not in value:
                        assert value["persisted"], value
                        self.saved = value["id"]
                        return dict(role="assistant", content="Done")
                    assert any(d["id"]==self.saved for d in value["documents"])
                    view = json.loads(next(m["content"] for m in request["messages"] if m["role"]=="user"))
                elif hasattr(self,"saved"):
                    return call("recall", query="open:"+self.saved)
                links = [dict(kind="supports",id=self.saved)] if hasattr(self,"saved") else []
                return call("encode", name="orux.overview", version=1, links=links,
                            sources=[view["window"][0]["id"]],
                            payload=dict(title="Larch", description="Release history",
                                         content=view["window"][0]["message"]))
        return super().run(request)


def run(args, root):
    study = args.lineage
    history, tests = scenario(args.seed, study)
    checkpoints = (64, 128) if study else CHECKPOINTS
    state = root / "state"
    meter = Evolution(False)
    enabled = args.worker != "none"
    def host(fresh=False, policy=None):
        return service(root, "host", meter, fresh, template=None, role=ROLE, window=32768,
                       experience_bytes=16384, discovery_window=8, memory="combined",
                       index_policy=policy or ("lineage" if study else "descriptive"))

    def log(kind, **fields):
        emit(dict(seed=args.seed,worker=args.worker,kind=kind,point=point,**fields))

    seen = set()
    for point in range(8,len(history)+1 if args.live else 17,8):
        meter.begin("script","foreground")
        with host(point==8) as (api,work):
            if point == 8 and enabled:
                api("brain/discovery-install", intake="automatic", hourly=1000)
            for i in range(point-8,point):
                message, fixture = history[i]
                practice = args.live and study and i%32 in (28,30)
                actor = MODELS[(i%32-28)//2] if practice else "script"
                meter.begin(actor,"foreground",fixture)
                thread = f"practice-{i}" if practice else f"team-{i//8}"
                reply = exchange(api,work,meter,f"train-{i}",thread,message,fixture)
                if practice:
                    log("practice", event=f"train-{i}", model=actor, reply=reply,
                        events=sorted(meter.delivered), **meter.counts())
        if enabled:
            meter.begin(args.worker if args.live else "script","discovery")
            with host() as (api,_):
                items = drain(api,meter)
                meter.check()
                assert Counter(i["state"] for i in items) == {"done": point//8}
            # Recovery can present a window again. Every delivery must cover exactly this batch.
            expected_events = [f"train-{i}" for i in range(point-8,point)]
            assert meter.inputs and all(v["events"] == expected_events for v in meter.inputs), meter.inputs
            writes = list(meter.attempts)
            log("window", view=meter.inputs[0], repeatedViews=meter.inputs[1:], offered=sorted(meter.offered),
                attempts=len(writes), errors=dict(Counter(meter.observed.get(key,(None,"missing"))[1]
                                                          for key in writes)), **meter.counts())
        docs = records(state)
        assert enabled or not docs
        for row in docs:
            key = (row["id"],row["revision"])
            if key not in seen:
                log("memory", **row)
                seen.add(key)
        current = {r["id"]:r["revision"] for r in docs}
        log("snapshot", current=current, versions=len(docs), digest=contents(docs))
        if point not in (checkpoints if args.live else (16,)):
            continue
        if not args.live:
            assert len(docs)==2 and docs[-1]["links"][0]["id"]==docs[0]["id"]
        frozen = root/"frozen"
        state.rename(frozen)
        variants = {"experience":frozen}
        if enabled and study:
            variants = dict.fromkeys(("lineage","direct","preview"),frozen)
        elif enabled:
            plain = root/"independent"
            shutil.copytree(frozen,plain)
            without_edges(plain,docs)
            variants = {"linked":frozen,"independent":plain}
        signatures = {name:fingerprint(path) for name,path in variants.items()}
        questions = tests[point] if args.live else {"smoke":("What is Larch?","OK")}
        for model in MODELS if args.live else ["script"]:
            for index,(case,(message,expected)) in enumerate(questions.items()):
                order = list(variants)
                if study:
                    pivot = (index+args.seed+(model==MODELS[0]))%len(order)
                    order = order[pivot:]+order[:pivot]
                if (index+args.seed+(model==MODELS[0]))%2:
                    order.reverse()
                for arm in order:
                    shutil.copytree(variants[arm],state)
                    assert fingerprint(state)==signatures[arm]
                    meter.begin(model,"foreground")
                    if not args.live:
                        meter.query = "open:"+docs[-1]["id"]
                    policy = arm if study and enabled else None
                    with host(policy=policy) as (api,work):
                        meter.started=time.monotonic()
                        answer=exchange(api,work,meter,"ask","fresh",message)
                        seconds=round(time.monotonic()-meter.started,3)
                    shutil.rmtree(state)
                    initial=meter.views[0]["experience"]
                    assert not initial["recent"] and not initial.get("compacted")
                    if not args.live:
                        assert meter.exposed["links"]==int(study or arm=="linked"), meter.exposed
                    log("trial", model=model,arm=arm,case=case,expected=expected,
                        answer=answer[:100],correct=answer==expected,seconds=seconds,
                        snapshot=signatures[arm],digest=contents(docs),
                        cards=[c["id"] for c in initial["memoryIndex"]],reads=meter.reads,
                        exposed=dict(meter.exposed),steps=[s for s,_ in meter.steps],
                        events=sorted(meter.delivered),**meter.counts(),
                        **(meter.report.stats() if study else {}))
        if enabled and not study:
            shutil.rmtree(plain)
        frozen.rename(state)


if __name__ == "__main__":
    parser=argparse.ArgumentParser()
    parser.add_argument("--worker",choices=(*MODELS,"none"),required=True)
    parser.add_argument("--seed",type=int,choices=SEEDS,required=True)
    parser.add_argument("--live",action="store_true")
    parser.add_argument("--lineage",action="store_true")
    args=parser.parse_args()
    args.model=MODELS[0]
    configure(args)
    if args.live and os.getenv("ORUX_TEST_DEDICATED_HOST")!="1":
        raise RuntimeError("Dedicated Host required")
    with tempfile.TemporaryDirectory() as folder:
        run(args,Path(folder))
