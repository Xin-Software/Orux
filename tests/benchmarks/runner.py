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
from brain_evaluation import response
from brain_profile_evaluation import MODEL, response_inputs, response_answer
from delayed_learning import drain
from learning_loop import service
from responses_probe import forward

ARMS = ("direct", "review", "fresh", "persistent", "discovery", "sequential")
MODELS = ("gpt-6-luna", "gpt-6-sol")
ROLE = "Solve the supplied problem. Use no external tools. Follow the required answer format."
INTERNAL = {"recall", "remember", "reflect", "evaluate", "predict", "encode", "define",
            "compact", "retire", "investigate", "explore", "consolidate", "attend"}


def automatic_response(body):
    if "max_output_tokens" in body:
        raise ValueError("Benchmarks require automatic output length")
    for attempt in range(3):
        try:
            return forward(body)
        except (json.JSONDecodeError, ConnectionError):
            if attempt == 2:
                raise
            time.sleep(2 ** attempt)


class Relay:
    def __init__(self, live):
        self.live = live
        self.phase = "foreground"
        self.capacity = []
        self.usage = []
        self.statuses = []
        self.limits = []
        self.error = None
        self.tools = []

    def chat(self, request):
        try:
            if self.error or len(self.usage) >= 24:
                raise RuntimeError("Inference limit")
            allowed = [t for t in request.get("tools", []) if t["function"]["name"] in INTERNAL]
            if self.live:
                inputs, tools = response_inputs(dict(request, tools=allowed))
                body = dict(model=MODEL.model, input=inputs, store=False, reasoning=dict(effort=MODEL.effort))
                if tools:
                    body["tools"] = tools
                result = automatic_response(body)
                self.usage.append(result["usage"])
                self.statuses.append(result["status"])
                self.limits.append((result.get("incomplete_details") or {}).get("reason"))
                answer = response_answer(result["output"])
            else:
                self.usage.append({})
                content = "OK"
                try:
                    turn = json.loads(request["messages"][-1]["content"])
                    if isinstance(turn, dict) and turn.get("stage") == "attention":
                        content = json.dumps(dict(contextId=turn["conversationId"], query="Problem"))
                except json.JSONDecodeError:
                    pass
                answer = dict(content=content)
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
def session(arm, live):
    probe = Relay(live)
    if arm in ("direct", "review"):
        yield probe, None
        return
    if live and os.getenv("ORUX_TEST_DEDICATED_HOST") != "1":
        raise RuntimeError("Prepare a dedicated Host account.")
    template = "sequential" if arm == "sequential" else None
    with tempfile.TemporaryDirectory() as root:
        with service(Path(root), "host", probe, True, role=ROLE, template=template,
                     window=32768) as (api, _):
            if arm == "discovery":
                api("brain/discovery-install", intake="automatic", hourly=64)
                api("brain/discovery-control", action="pause")
            yield probe, api


def ask(state, arm, prompt, index, row, *, conversation=None):
    probe, api = state
    probe.usage.clear()
    probe.statuses.clear()
    probe.limits.clear()
    probe.tools.clear()
    started = time.monotonic()
    if api:
        receipt = response(api, conversation or f"session-{index}", f"case-{index}", prompt)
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
    if probe.live:
        row.update(status=probe.statuses[-1], limit=next((v for v in probe.limits if v), None),
                   inputTokens=sum(u["input_tokens"] for u in probe.usage),
                   outputTokens=sum(u["output_tokens"] for u in probe.usage),
                   maxCallOutput=max(u["output_tokens"] for u in probe.usage))
    row.update(outputPolicy="automatic", transport="responses", seconds=round(time.monotonic() - started, 3), calls=len(probe.usage),
               tokens=sum(u.get("total_tokens", 0) for u in probe.usage), tools=list(probe.tools),
               promptHash=hashlib.sha256(prompt.encode()).hexdigest())
    return answer.strip()


def configure(args):
    MODEL.model = args.model
    if args.live and not os.getenv("ORUX_TESTING_OPENAI_KEY"):
        raise RuntimeError("Missing evaluation key")


def emit(row):
    print("RESULT", json.dumps(row, separators=(",", ":")), flush=True)
