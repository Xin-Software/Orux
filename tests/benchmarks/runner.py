"""Run one ordered sequence per installation. Only the evaluator sees labels."""
import hashlib
import json
import os
from contextlib import contextmanager
from pathlib import Path
import sys
import tempfile
import time

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from autonomous import call as tool_call
from brain_evaluation import response
from brain_profile_evaluation import MODEL, decide
from delayed_learning import drain
from learning_loop import service
from responses_probe import forward
import decide as native

ARMS = ("direct", "review", "fresh", "persistent", "discovery", "sequential")
MODELS = ("gpt-6-luna", "gpt-6-sol")
ROLE = "Solve the supplied problem. Use no external tools. Follow the required answer format."
INTERNAL = {"recall", "remember", "reflect", "evaluate", "predict", "encode", "define",
            "compact", "retire", "investigate", "explore", "consolidate", "attend"}


class Relay:
    def __init__(self, live):
        self.live = live
        self.phase = "foreground"
        self.capacity = []
        self.usage = []
        self.error = None
        self.tools = []
        self.decision_version = None
        self.script_call = False
        self.optional = False
        self.script_route = "DECIDE"
        self.reset_turn()

    def reset_turn(self):
        self.route = self.advice = None
        self.advisers = self.decision_tokens = 0
        self.delivered = self.offered = False
        self.trace = []

    def chat(self, request):
        try:
            if self.error or len(self.usage) >= 24:
                raise RuntimeError("Inference limit")
            system = [str(m["content"]) for m in request["messages"] if m["role"] == "system"]
            router = self.decision_version and any(native.ROUTER in s for s in system)
            adviser = self.decision_version and any(native.ADVISER in s for s in system)
            if (router or adviser) and request.get("tools"):
                raise ValueError("Decision workflow requested tools")
            if self.advice and not adviser:
                for m in request["messages"]:
                    if m["role"] not in ("user", "tool"):
                        continue
                    body = str(m["content"])
                    if self.advice in body or json.dumps(self.advice, ensure_ascii=False)[1:-1] in body:
                        self.delivered = True
                        self.trace[-1]["seen"] = m["role"]
            allowed = [t for t in request.get("tools", []) if t["function"]["name"] in INTERNAL
                       or (self.optional and t["function"]["name"] == "decide")]
            offered = any(t["function"]["name"] == "decide" for t in allowed)
            self.offered |= offered
            if self.live:
                messages = request["messages"]
                if allowed or any(m.get("tool_calls") for m in messages):
                    answer = decide(dict(request, tools=allowed), self.usage)
                else:
                    result = forward(dict(model=MODEL.model, input=messages, store=False,
                                          reasoning=dict(effort=MODEL.effort), max_output_tokens=768))
                    self.usage.append(result["usage"])
                    answer = dict(content="".join(
                        part["text"] for item in result["output"] if item["type"] == "message"
                        for part in item["content"] if part["type"] == "output_text"))
            else:
                self.usage.append({})
                content = "OK"
                try:
                    turn = json.loads(request["messages"][-1]["content"])
                    if isinstance(turn, dict) and turn.get("stage") == "attention":
                        content = json.dumps(dict(contextId=turn["conversationId"], query="Problem"))
                except json.JSONDecodeError:
                    pass
                if router:
                    content = self.script_route
                if adviser:
                    content = "Synthetic advice for the current request."
                answer = dict(content=content)
                if offered and self.script_call and "decide" not in self.tools:
                    answer = tool_call("decide", question="Compare the options.")
            if router or adviser:
                self.decision_tokens += self.usage[-1].get("total_tokens", 0)
                if router:
                    value = answer["content"]
                    self.route = value if value in ("DIRECT", "DECIDE", "RECONSIDER") else "invalid"
                else:
                    self.advisers += 1
                    self.advice = answer["content"]
                    detail = result.get("incomplete_details") if self.live else None
                    self.trace.append(dict(chars=len(self.advice), seen=None,
                        output=self.usage[-1].get("output_tokens"), limit=(detail or {}).get("reason") == "max_output_tokens"))
            for call in answer.get("tool_calls", []):
                name = call["function"]["name"]
                if name not in {t["function"]["name"] for t in allowed}:
                    raise ValueError("Unexpected tool")
                self.tools.append(name)
            return dict(role="assistant", **answer)
        except Exception as exc:
            self.error = self.error or exc
            return dict(role="assistant", content="Evaluation stopped.")

    def check(self):
        if self.error:
            raise self.error


@contextmanager
def session(arm, live, role=ROLE):
    probe = Relay(live)
    if arm in ("direct", "review"):
        yield probe, None
        return
    if live and os.getenv("ORUX_TEST_DEDICATED_HOST") != "1":
        raise RuntimeError("Prepare a dedicated Host account.")
    template = "sequential" if arm == "sequential" else None
    with tempfile.TemporaryDirectory() as root:
        with service(Path(root), "host", probe, True, role=role, template=template,
                     extra_workflows=("decide",) if arm in native.ARMS else (), window=32768) as (api, _):
            if arm in native.ARMS:
                probe.optional = arm.startswith("callable")
                probe.decision_version = native.install(api, arm)
            if arm == "discovery":
                api("brain/discovery-install", intake="automatic", hourly=64)
                api("brain/discovery-control", action="pause")
            yield probe, api


def ask(state, arm, prompt, index, row, *, conversation=None):
    probe, api = state
    probe.reset_turn()
    probe.usage.clear()
    probe.tools.clear()
    started = time.monotonic()
    if api:
        receipt = response(api, conversation or f"session-{index}", f"case-{index}", prompt)
        if probe.decision_version:
            native.observe(api, receipt["runId"], probe, row)
        probe.check()
        if receipt["state"] != "handled":
            if receipt["state"] != "failed" or not probe.usage:
                raise RuntimeError("Unsettled turn")
            reason = receipt.get("reason")
            row["failure"] = reason if reason in (
                "missing_disposition", "invalid_brain_disposition", "invalid_attention",
                "invalid_attention_output", "invalid_model_output") else "unhandled"
        answer = (receipt.get("reply") or "") if receipt["state"] == "handled" else ""
        if arm == "discovery":
            before = len(probe.usage)
            row["queued"] = len(drain(api, probe))
            row["discoveryCalls"] = len(probe.usage) - before
            row["discoveryTokens"] = sum(u.get("total_tokens", 0) for u in probe.usage[before:])
            probe.check()
            if probe.capacity:
                raise RuntimeError("Discovery capacity")
    else:
        messages = [dict(role="system", content=ROLE), dict(role="user", content=prompt)]
        answer = probe.chat(dict(messages=messages))["content"]
        probe.check()
        if arm == "review":
            row["draft"] = answer
            messages += [dict(role="assistant", content=answer),
                         dict(role="user", content="Check the solution. Return only the final answer.")]
            answer = probe.chat(dict(messages=messages))["content"]
            probe.check()
    row.update(transport="responses", seconds=round(time.monotonic() - started, 3), calls=len(probe.usage),
               tokens=sum(u.get("total_tokens", 0) for u in probe.usage), tools=list(probe.tools),
               promptHash=hashlib.sha256(prompt.encode()).hexdigest())
    return answer.strip()


def configure(args):
    MODEL.model = args.model
    if args.live and not os.getenv("ORUX_TESTING_OPENAI_KEY"):
        raise RuntimeError("Missing evaluation key")


def emit(row):
    print("RESULT", json.dumps(row, separators=(",", ":")), flush=True)
