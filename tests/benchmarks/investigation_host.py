"""Use the real Host operator context. Keep experimental memory calls inside the test relay."""
import json
import os
from pathlib import Path
import random
import shutil
import tempfile
import time

from frozen_host import hydrate
from frozen_rank import archive
from investigation import ARMS, GUIDE, PROMPTS, Index, Session, cases, interface, plan
from runner import MODEL, automatic_response, response_answer, response_inputs
from unified_host import Evolution, ROLE, emit, exchange, fingerprint, history, mature, service


class Investigator(Evolution):
    study = None

    def run(self,request):
        if self.study is None:
            return super().run(request)
        last = request["messages"][-1]
        view = json.loads(last["content"]) if last["role"]=="user" else {}
        if view.get("stage")!="operator":
            return super().run(request)
        exp = view["experience"]
        assert not exp["recent"] and not exp.get("compacted")
        self.views.append(view)
        self.cards = [c["id"] for c in exp["memoryIndex"]]
        arm = self.study.arm
        if arm not in ARMS[:4]:
            exp["navigation"] = GUIDE+"Use search_memory or open_memory. Follow links as useful."
        if arm!="control":
            exp["navigation"] += " "+PROMPTS.get(arm,PROMPTS["investigate"])
        if arm in ARMS[5:]:
            exp["available"] = len(self.study.index.graph)
        if arm!="control":
            last["content"] = json.dumps(view,separators=(",",":"))
        offered = [t for t in request["tools"] if t["function"]["name"]=="recall"]
        assert len(offered)==1
        inputs,native = response_inputs(dict(request,tools=offered))
        tools = interface(arm,native)
        self.capped = False
        self.rejected = False
        for turn in range(7):
            if not self.live:
                self.usage.append({})
                name = tools[0]["name"]
                self.study.call(name,json.dumps(dict(query="Larch")))
                return dict(role="assistant",content="OK")
            body = dict(model=MODEL.model,input=inputs,store=False,reasoning=dict(effort="low"))
            if turn<6:
                body["tools"] = tools
            else:
                self.capped = True
            try:
                result = automatic_response(body)
            except RuntimeError as error:
                if not str(error).startswith("HTTP 400 invalid_prompt "):
                    raise
                self.rejected = True
                return dict(role="assistant",content="PROVIDER_REJECTED")
            self.usage.append(result["usage"])
            reply = response_answer(result["output"])
            if not reply["tool_calls"]:
                return dict(role="assistant",content=reply["content"])
            for call in reply["tool_calls"]:
                fn = call["function"]
                assert fn["name"] in {t["name"] for t in tools}
                self.tools.append(fn["name"])
                inputs.append(dict(type="function_call",call_id=call["id"],**fn))
                data = self.study.call(fn["name"],fn["arguments"])
                inputs.append(dict(type="function_call_output",call_id=call["id"],
                                   output=json.dumps(data,separators=(",",":"))))
        raise RuntimeError("Unexpected call on final answer")


def run(root,worker,seed,point,model,live):
    turns,_ = history(seed)
    authored,redirects,old,digest = archive(worker,seed,point)
    state = root/"state"
    meter = Investigator(False)
    def host(fresh=False):
        return service(root,"host",meter,fresh,template=None,role=ROLE,window=32768,
                       experience_bytes=4096,discovery_window=8,memory="combined",index_policy="unified")
    meter.begin("script","foreground")
    with host(True) as (api,work):
        for i,(message,fixture) in enumerate(turns[:point]):
            meter.begin("script","foreground",fixture)
            assert exchange(api,work,meter,f"train-{i}",f"team-{i//32}",message,fixture)=="OK"
    mature(state,0,point)
    graph = hydrate(state,authored,redirects,point,0)
    frozen = root/"frozen"
    state.rename(frozen)
    snapshot = fingerprint(frozen)
    index = Index(frozen,graph,redirects,**({} if live else {"encoder":lambda ts:([[1.]]*len(ts),0)}))
    emit(dict(kind="index",worker=worker,seed=seed,point=point,model=model,
              archive=digest,snapshot=snapshot,nodes=len(graph),embedding=index.tokens))
    tasks = cases(seed,point)
    order = list(plan(seed,point)) if live else [("rationale",a,1) for a in ARMS]
    random.Random(f"{seed}-{worker}-{model}-{point}").shuffle(order)
    starters = {}
    for case,arm,repeat in order:
        message,expected = tasks[case]
        shutil.copytree(frozen,state)
        assert fingerprint(state)==snapshot
        meter.begin(model if live else "script","foreground")
        meter.study = Session(index,arm)
        with host() as (api,work):
            start = time.monotonic()
            answer = exchange(api,work,meter,"ask","fresh",message)
            elapsed = round(time.monotonic()-start,3)
        shutil.rmtree(state)
        assert starters.setdefault(case,meter.cards)==meter.cards
        if case in old:
            assert old[case]==meter.cards
        emit(dict(kind="trial",case=case,arm=arm,repeat=repeat,answer=answer[:120],
                  correct=answer==expected,seconds=elapsed,embedding=meter.study.tokens,
                  cards=meter.cards,trace=meter.study.trace,capped=meter.capped,rejected=meter.rejected,**meter.counts()))


if __name__=="__main__":
    live = os.getenv("LIVE")=="1"
    if live:
        assert os.environ["ORUX_TEST_DEDICATED_HOST"]=="1" and os.environ["ORUX_TESTING_OPENAI_KEY"]
    with tempfile.TemporaryDirectory() as folder:
        run(Path(folder),os.getenv("WORKER","sol"),int(os.getenv("SEED","602")),
            int(os.getenv("POINT","64")),os.getenv("READER","gpt-6-sol"),live)
