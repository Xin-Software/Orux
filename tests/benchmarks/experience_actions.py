"""Exercise prediction records and first actions after retiring context on the isolated Zephyr fixture."""
import argparse
from datetime import datetime
from pathlib import Path
import re
import secrets
import tempfile

from runner import (INTERNAL, MODEL, MODELS, automatic_response, configure, drain, emit,
                    response_answer, response_inputs, service)
from autonomous import ROLE, retire, snapshot
from delayed_learning import Probe
from learning_loop import JOB, publish_fixture


class ActionProbe(Probe):
    def answer(self, request, turn, replies):
        if not self.live:
            if turn.get("stage") == "discovery" and turn.get("origin") == "verify":
                assert [x["exitCode"] for x in turn["observation"]["tools"]] == [0]
                return dict(content="Done")
            return super().answer(request, turn, replies)
        allowed = INTERNAL if self.phase == "discovery" else INTERNAL | {"shell"}
        offered = [t for t in request.get("tools", []) if t["function"]["name"] in allowed]
        inputs, tools = response_inputs(dict(request, tools=offered))
        body = dict(model=MODEL.model, input=inputs, store=False, reasoning=dict(effort=MODEL.effort))
        if tools:
            body["tools"] = tools
        result = automatic_response(body)
        self.usage.append(result["usage"])
        answer = response_answer(result["output"])
        for call in answer.get("tool_calls", []):
            fn = call["function"]
            if fn["name"] not in {t["function"]["name"] for t in offered}:
                raise ValueError("Tool outside fixture")
            if fn["name"] == "shell":
                import json
                command = json.loads(fn["arguments"])["command"]
                if not re.fullmatch(r"python3 pack\.py [a-zA-Z0-9]+", command):
                    raise ValueError("Command outside fixture")
        return answer


def exercise(args, root):
    probe = ActionProbe(args.live)
    role = ROLE.replace("Each job is independent.", "Jobs use the same installation.")
    if args.request:
        role += (" Before the first shell action of each job, call the internal predict function once. "
                 "Predict whether that command will exit successfully. Use target shell. "
                 "Include a confidence percentage and a testable criterion.")
    original, changed = ("z" + secrets.token_hex(4) for _ in range(2))
    for i, (event, mode) in enumerate((("first", original), ("later", original),
                                        ("change", changed), ("verify", changed))):
        before = len(probe.usage)
        with service(root, "host", probe, i == 0, role=role, template=None) as (api, work):
            if args.discovery and not i:
                api("brain/discovery-install", intake="automatic", hourly=64)
                api("brain/discovery-control", action="pause")
            if api("brain/contexts"):
                raise RuntimeError("Unretired context")
            receipt = publish_fixture(api, work, event, mode, i+1, JOB)
            data = probe.record(api, event, mode)
            actions = data["actions"]
            retire(api)
            start = len(probe.usage)
            queue = drain(api, probe) if args.discovery else []
            promises = [p for p in api("brain/promises") if p["sourceEventId"] == event]
            bound = [p for p in promises if actions and p.get("action") and
                     p["action"]["callId"] == actions[0]["id"] and
                     datetime.fromisoformat(p["created"]).timestamp() <= actions[0]["at"]/1e9]
            docs = snapshot(api)
            emit(dict(model=args.model, live=args.live, repetition=args.repetition, requested=args.request,
                      discovery=args.discovery, event=event, handled=receipt["state"] == "handled",
                      attempted=bool(actions), firstSuccess=data["applied"], corrected=data["corrected"],
                      success=bool(actions and actions[-1]["exit"] == 0), delivered=data["delivered"],
                      tools=data["tools"], stored=any(mode in str(d["payload"]) for d in docs),
                      queued=len(queue), backgroundCalls=len(probe.usage)-start,
                      promises=len(promises), beforeAction=len(bound),
                      evaluations=[p.get("evaluation") for p in bound],
                      calls=len(probe.usage)-before, errors=len(probe.errors),
                      tokens=sum(x.get("total_tokens", 0) for x in probe.usage[before:])))
            if not args.live and args.discovery:
                assert not probe.errors, probe.errors
                assert data["applied"] if event in ("later", "verify") else data["corrected"]
            if probe.capacity:
                raise RuntimeError("Discovery capacity")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--model", choices=MODELS, required=True)
    parser.add_argument("--live", action="store_true")
    parser.add_argument("--request", action="store_true")
    parser.add_argument("--discovery", action="store_true")
    parser.add_argument("--repetition", type=int, default=1)
    args = parser.parse_args()
    configure(args)
    with tempfile.TemporaryDirectory() as directory:
        exercise(args, Path(directory))
