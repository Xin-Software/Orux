"""Observe native requests without editing dialogue or injecting an archive."""
import argparse
import json
import os
from pathlib import Path
import tempfile
import time

from episode_host import sequence, ROLE
from runner import (INTERNAL, MODEL, MODELS, Relay, automatic_response, configure, emit,
                    response, response_answer, response_inputs, service)

COMMAND = "python3 inspect_once.py"


class Native(Relay):
    def start(self, fixture, query=None):
        self.usage.clear()
        self.tools.clear()
        self.views, self.rounds = [], []
        self.inspect = bool(fixture)
        self.query = query

    def chat(self, request):
        try:
            return self.run(request)
        except Exception as error:
            self.error = self.error or error
            return dict(role="assistant",content="Evaluation stopped.")

    def run(self, request):
        if self.error or len(self.usage) >= (120 if self.phase == "discovery" else 24):
            raise RuntimeError("Inference limit")
        messages = request["messages"]
        last = messages[-1]
        if last["role"]=="user":
            if getattr(self, "phase", "foreground") != "discovery":
                users = [m["content"] for m in messages if m["role"] == "user"]
                replies = [m["content"] for m in messages if m["role"] == "assistant"]
                recent = [dict(message=user, reply=reply)
                          for user, reply in zip(users[:-1], replies, strict=True)]
                ids = [key for m in messages if m["role"] == "system"
                       and m["content"].startswith("Earlier memories: ")
                       for key in m["content"].split()[2:]]
                self.views.append(dict(message=last["content"],
                                       experience=dict(recent=recent, compacted=ids)))
        allowed = INTERNAL | ({"shell"} if self.inspect else set())
        offered = [t for t in request.get("tools",[]) if t["function"]["name"] in allowed]
        inputs, tools = response_inputs(dict(request,tools=offered))
        if self.views:
            self.rounds.append(json.dumps(inputs))
        if self.live:
            body = dict(model=MODEL.model, input=inputs, store=False, reasoning=dict(effort="low"))
            if tools:
                body["tools"] = tools
            result = automatic_response(body)
            self.usage.append(result["usage"])
            answer = response_answer(result["output"])
        else:
            self.usage.append({})
            answer = dict(content="OK")
            if tools and not self.tools and (self.inspect or self.query):
                name = "shell" if self.inspect else "search_memory"
                args = dict(command=COMMAND) if self.inspect else dict(query=self.query.removeprefix("search:"))
                fn = dict(name=name,arguments=json.dumps(args))
                answer = dict(content="",tool_calls=[dict(id="probe",type="function",function=fn)])
            elif self.tools == ["search_memory"] and self.query:
                result = json.loads(json.loads(last["content"])["value"])
                ids = [card["id"] for card in result["cards"]]
                if ids:
                    fn = dict(name="read_memory",arguments=json.dumps(dict(ids=ids)))
                    answer = dict(content="",tool_calls=[dict(id="read",type="function",function=fn)])
        for call in answer.get("tool_calls",[]):
            fn = call["function"]
            if fn["name"] not in {t["name"] for t in tools}:
                raise ValueError("Unexpected call")
            if fn["name"]=="shell":
                if not self.inspect or json.loads(fn["arguments"])!={"command":COMMAND}:
                    raise ValueError("Outside read-only fixture")
                self.inspect=False
            self.tools.append(fn["name"])
        return dict(role="assistant",**answer)


def trial(args,seed,root):
    probe = Native(args.live)
    budget = dict(native=4096,wide=16384,default=None)[args.arm]
    tasks = list(sequence(seed))
    split = next(i for i,t in enumerate(tasks) if t.kind=="reset")
    original = None
    for start,end in ((0,split),(split,len(tasks))):
        with service(root,"host",probe,start==0,role=ROLE,template=None,window=32768,
                     experience_bytes=budget) as (api,work):
            for i in range(start,end):
                t = tasks[i]
                query = original if not args.live and i==23 else None
                probe.start(t.fixture,query)
                message = t.message
                path = work/"inspect_once.py"
                if t.fixture:
                    message = message.replace("Call inspect_once",f"Use shell to run exactly {COMMAND}")
                    with path.open("x") as script:
                        script.write("print("+repr(t.fixture)+")\n")
                        os.fchmod(script.fileno(),0o644)
                before = time.monotonic()
                try:
                    receipt = response(api,t.thread,f"case-{i}",message)
                    probe.check()
                finally:
                    if t.fixture:
                        path.unlink()
                status = receipt["state"]
                if status=="handled" and not probe.views:
                    raise ValueError("Missing native input")
                view = probe.views[0] if probe.views else {}
                history = view.get("experience",view)
                if probe.views and view["message"] != message:
                    raise ValueError("Operator message changed")
                recent = history.get("recent",[])
                if not args.live and budget:
                    assert status=="handled",(i,status,receipt.get("reason"))
                    if i==4:
                        original = recent[-1]["message"]
                        assert original and t.expected not in original
                    if i==9:
                        assert len(recent)==9
                    if i==11 and budget==4096:
                        assert history["compacted"] and not recent
                    if i==23:
                        assert original and len(probe.rounds)>1 and t.expected in probe.rounds[-1]
                emit(dict(model=args.model,arm=args.arm,seed=seed,i=i,kind=t.kind,status=status,
                          correct=status=="handled" and (receipt.get("reply") or "").strip()==t.expected,
                          calls=len(probe.usage),tokens=sum(u.get("total_tokens",0) for u in probe.usage),
                          seconds=round(time.monotonic()-before,3),tools=list(probe.tools),
                          recent=len(recent),compacted=bool(history.get("compacted")),
                          index=len(history.get("memoryIndex",[])),visible=t.expected in str(history),
                          delivered=any(t.expected in r for r in probe.rounds)))


if __name__=="__main__":
    p=argparse.ArgumentParser()
    p.add_argument("--model",choices=MODELS,required=True)
    p.add_argument("--arm",choices=("default","native","wide"),required=True)
    p.add_argument("--seed",type=int,nargs="+",required=True)
    p.add_argument("--live",action="store_true")
    args=p.parse_args()
    configure(args)
    if args.live and os.getenv("ORUX_TEST_DEDICATED_HOST")!="1":
        raise RuntimeError("Dedicated Host required")
    for seed in args.seed:
        with tempfile.TemporaryDirectory() as directory:
            trial(args,seed,Path(directory))
