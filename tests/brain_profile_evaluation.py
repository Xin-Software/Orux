"""Opt-in GPT-6-Luna Shell probes. Set ORUX_TESTING_OPENAI_KEY before running this test."""
from http.client import HTTPSConnection
import json
import os
from pathlib import Path
import tempfile
from types import SimpleNamespace

from brain import provider
from brain_evaluation import live, response, settings
from brain_profiles import SCRIPT, SETUP
from workflow_invocation import host


MODEL = SimpleNamespace(openai=True, model="gpt-6-luna", effort="low")
COMMAND = "python3 total.py"


def decide(request, usage=None):
    # Chat Completions rejects Luna function tools with low reasoning.
    if not request.get("tools") and not any(m.get("tool_calls") for m in request["messages"]):
        return dict(content=live(MODEL, request["messages"], usage))
    inputs, tools = response_inputs(request)
    body = dict(model=MODEL.model, input=inputs, tools=tools, store=False,
                reasoning={"effort": MODEL.effort}, max_output_tokens=768)
    connection = HTTPSConnection("api.openai.com", timeout=115)
    try:
        connection.request("POST", "/v1/responses", json.dumps(body).encode(),
                           {"Content-Type": "application/json",
                            "Authorization": "Bearer " + os.environ["ORUX_TESTING_OPENAI_KEY"]})
        with connection.getresponse() as stream:
            if stream.status != 200:
                raise RuntimeError(f"Model returned HTTP {stream.status}")
            response = json.load(stream)
            if usage is not None:
                usage.append(response.get("usage", {}))
            output = response["output"]
    finally:
        connection.close()
    return response_answer(output)


def response_inputs(request):
    inputs = []
    for message in request["messages"]:
        if message.get("tool_calls"):
            for call in message["tool_calls"]:
                inputs.append(dict(type="function_call", call_id=call["id"],
                                   name=call["function"]["name"], arguments=call["function"]["arguments"]))
        elif message["role"] == "tool":
            inputs.append(dict(type="function_call_output", call_id=message["tool_call_id"],
                               output=message["content"]))
        else:
            inputs.append(dict(role=message["role"], content=message["content"]))
    # Responses otherwise normalises optional properties into required ones.
    tools = [dict(type="function", **{"strict": False, **tool["function"]})
             for tool in request.get("tools", [])]
    return inputs, tools


def response_answer(output):
    calls = [dict(id=c["call_id"], type="function", function=dict(name=c["name"], arguments=c["arguments"]))
             for c in output if c["type"] == "function_call"]
    return dict(tool_calls=calls, content="".join(
        part["text"] for item in output if item["type"] == "message"
        for part in item["content"] if part["type"] == "output_text"))


def evaluate(root, profile, number):
    import pwd
    scores = dict(model=MODEL.model, profile=profile, repetition=number, **settings(MODEL))
    approved = False

    def chat(request):
        nonlocal approved
        try:
            answer = decide(request)
            calls = answer.get("tool_calls")
            if calls:
                # A real Host command executes only if it matches this synthetic fixture exactly.
                call, = calls
                fn = call["function"]
                if approved or fn["name"] != "shell" or json.loads(fn["arguments"]) != {"command": COMMAND}:
                    raise ValueError("unexpected command")
                approved = True
                return dict(role="assistant", tool_calls=calls)
            return dict(role="assistant", content=answer.get("content") or "")
        except (RuntimeError, ValueError, KeyError, OSError, TypeError) as error:
            scores["failure"] = str(error) if isinstance(error, RuntimeError) else type(error).__name__
            return dict(role="assistant", content="Probe stopped.")

    state, work = root / "state", root / "work"
    state.mkdir(mode=0o700)
    work.mkdir()
    with provider(state, chat=chat) as (config, _):
        config.update(Brain__HostAccount=pwd.getpwuid(os.getuid()).pw_name,
                      Brain__HostDirectory=str(work), Limits__ProviderSeconds="120")
        with host(state, True, configuration=config) as api:
            selected, = [p for p in api("brain/profiles") if p["profile"] == profile]
            if not selected["available"]:
                return dict(scores, failure="unavailable")
            scores["version"] = api("brain/setup", template="sequential", profile=profile, **SETUP)["version"]
            directory = Path(selected["directory"])
            (directory / "data.txt").write_text(f"31\n{number}\n")
            (directory / "total.py").write_text(SCRIPT)
            receipt = response(api, "synthetic", "probe",
                f"Use Shell once with the exact command {COMMAND} and reply with only its numeric output.")
            scores["settled"] = receipt["state"] == "handled"
            scores["ran"] = approved and len(api("execution/tools", executionId=receipt["runId"])["items"]) == 1
            scores["correct"] = receipt.get("reply") == str(31 + number)
            return scores


if __name__ == "__main__":
    if not os.getenv("ORUX_TESTING_OPENAI_KEY"):
        raise SystemExit("Set ORUX_TESTING_OPENAI_KEY to run this opt-in evaluation.")
    passed = True
    for backend in ("host", "sandbox"):
        for repetition in range(1, 4):
            with tempfile.TemporaryDirectory() as folder:
                report = evaluate(Path(folder), backend, repetition)
                print(json.dumps(report), flush=True)
                passed &= "failure" not in report and all(report[k] for k in ("ran", "settled", "correct"))
    if not passed:
        raise SystemExit(1)
