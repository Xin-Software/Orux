"""A single Orux Managed Agent activity with no brain and a new session per question."""
from contextlib import contextmanager
import json
import os
from pathlib import Path
import tempfile
import time

from runner import MODEL, ROLE, forward
from brain import provider
from openai_session_smoke import completed
from workflow_invocation import host, publish, ref, ret, route, row, typed_graph

WORKFLOW = "model-baseline"


class Agent:
    def __init__(self, live):
        self.live = live
        self.error = None
        self.result = None

    def send(self, body):
        try:
            if (self.result is not None or self.error or body.get("tools") or body.get("store") is not False
                    or body["model"] != MODEL.model or body["reasoning"]["effort"] != "low"
                    or body["max_output_tokens"] != 768 or "previous_response_id" in body):
                raise ValueError("Unexpected Managed Agent request")
            if not self.live:
                self.result = completed(MODEL.model, dict(content="OK"))
            else:
                for attempt in range(3):
                    try:
                        self.result = forward(body)
                        break
                    except (json.JSONDecodeError, ConnectionError, TimeoutError):
                        if attempt == 2:
                            raise
                        time.sleep(2 ** attempt)
            return self.result
        except Exception as error:
            self.error = error
            return completed(MODEL.model, dict(content="Evaluation stopped."))

    def answer(self, api, prompt, metrics):
        self.result = None
        sid = api("session/start", workflow=WORKFLOW)["sessionId"]
        rid = api("run/submit", sessionId=sid, input={"value": prompt}, idempotencyKey=sid)["runId"]
        deadline = time.monotonic() + 150
        while time.monotonic() < deadline:
            run = api("run/get", runId=rid)
            if run["state"] in ("completed", "failed", "interrupted", "cancelled", "uncertain"):
                break
            time.sleep(.05)
        else:
            raise TimeoutError("Managed Agent")
        if self.error:
            raise self.error
        if not self.result or run["state"] not in ("completed", "failed"):
            raise RuntimeError("Unsettled Managed Agent run")
        usage = self.result["usage"]
        metrics.update(calls=1, tokens=usage["total_tokens"], inputTokens=usage["input_tokens"],
                       outputTokens=usage["output_tokens"], tools=[], status=self.result["status"],
                       limit=(self.result.get("incomplete_details") or {}).get("reason"))
        if run["state"] == "failed":
            metrics["failure"] = "failed"
            return ""
        return run["result"].strip()


@contextmanager
def managed(live):
    if live and os.getenv("ORUX_TEST_DEDICATED_HOST") != "1":
        raise RuntimeError("Prepare a dedicated Host account.")
    agent = Agent(live)
    with tempfile.TemporaryDirectory() as directory:
        root = Path(directory)
        with provider(root, chat=agent.send, window=32768) as (config, _):
            path = Path(config["ORUX_MODEL_PROFILES"])
            profile, = json.loads(path.read_text())
            profile.update(Model=MODEL.model, Workflows=[WORKFLOW], ReasoningEffort="low",
                           ContextTokens=32768, OutputCap=768, ChatSimulator=False)
            path.write_text(json.dumps([profile]))
            config["Limits__ProviderSeconds"] = "120"
            binary = Path("/opt/orux/Orux.AI") if live else None
            with host(root, True, binary=binary, configuration=config) as api:
                work = dict(row("solve", "Managed Agent", "", [route("done", "Done", "ret")]),
                            model="check", instructions=ROLE, history=False, tools=[], value=ref("ports.entry.done"))
                publish(api, typed_graph(WORKFLOW, [work, ret("ret", "ports.solve.done")]))
                yield agent, api
