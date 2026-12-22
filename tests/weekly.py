"""Exercise weekly admission through the real model client and one persistent installation."""
from pathlib import Path
import json
import tempfile

from brain import provider
from callable_brain import call
from cognition import send
from workflow_invocation import host


def configure(root, config, tokens=50000, **changes):
    path = root / "policy.json"
    model = dict(provider="openai", model="check", inputBound=16000, outputBound=8192,
                 priceVersion="fixture-1", inputPerMillion=2, outputPerMillion=8)
    policy = dict(tokens=tokens, gbp=1, models=[model])
    policy.update(changes)
    path.write_text(json.dumps({"weekly": policy}))
    return dict(config, ORUX_LIMITS=str(path))


def exercise(root):
    dispatched = []
    def chat(request):
        dispatched.append(request)
        messages = request["messages"]
        if "inspect" in str(messages) and messages[-1]["role"] != "tool":
            return call("progress")
        return dict(role="assistant", content="OK")

    with provider(root, chat=chat) as (config, requests):
        with host(root, True, configuration=configure(root, config)) as api:
            api("brain/setup", model="check", identity="Atlas", instructions="Answer.")
            assert send(api, "question", "a", "inspect")["reply"] == "OK"
            assert len(requests) == 2
            assert "resetAt" not in str(dispatched[-1]) and "allowance" not in str(dispatched[-1])
            assert "resetAt" in api("brain/budget")
            assert api("brain/template", capability="budget")["id"] == "budget"
            usage = api("brain/budget")
            assert usage["usedTokens"] == 32 and usage["remainingTokens"] == 49968, usage
            assert usage["calculatedGbp"] == 0.000136
            charges = api("brain/charges")["items"]
            assert len(charges) == 2 and all(c["priceVersion"] == "fixture-1" for c in charges)
        with host(root, True, configuration=configure(root, config, 16040)) as api:
            assert api("brain/budget")["remainingTokens"] == 16008
            assert send(api, "new", "b", "OK")["reply"] == "OK"
            assert 8 in (dispatched[-1].get("max_tokens"), dispatched[-1].get("max_completion_tokens"))
            assert api("brain/budget")["usedTokens"] == 48


def window(root):
    """Keep refusal details even when the activity maps failure to an ordinary outcome."""
    from brain import wait
    with provider(root, window=2048) as (config, requests):
        with host(root, True, configuration=config) as api:
            api("brain/setup", model="check", identity="Atlas", instructions="Answer.")
            api("brain/send", eventId="tiny", conversationId="tiny", text="Hello")
            receipt = wait(api, "tiny", "tiny", "failed")
            row, = api("brain/resources", runId=receipt["runId"])["items"]
            pressure = row["usage"]["pressure"]
            assert not requests and pressure["reason"] == "token_window_limit", pressure
            assert pressure["failedActivity"] == "reason", pressure
            bound = pressure["refusal"]
            assert bound["limit"] == 2048 and bound["requested"] >= 2048
            assert bound["unit"] == "tokens" and bound["remaining"] == 0
            print(json.dumps(pressure))


def resume(root):
    import pwd
    import sqlite3
    from brain import wait
    from discovery import until
    from workflow_invocation import state_directory
    directory = root / "work"
    directory.mkdir()
    output = directory / "counter"
    calls = []

    def chat(request):
        calls.append(request)
        if len(calls) == 1:
            return call("shell", command="echo run >>counter; echo saved")
        return dict(role="assistant", content="Finished")

    with provider(root, chat=chat) as (config, _):
        config.update(Brain__HostAccount=pwd.getpwuid(os.getuid()).pw_name,
                      Brain__HostDirectory=str(directory))
        config = configure(root, config, 16014)
        with host(root, True, configuration=config) as api:
            api("brain/setup", model="check", identity="Atlas", instructions="Answer.", profile="host")
            api("brain/send", eventId="job", conversationId="work", text="Do the job")
            item = wait(api, "work", "job", "deferred")
            assert item["reason"] == "weekly_budget_exhausted" and len(calls) == 1
            assert output.read_text() == "run\n"
            assert api("brain/budget")["usedTokens"] == 16
        # Simulate the passage of one week without editing any effect or receipt.
        with sqlite3.connect(state_directory(root) / "orux.db") as db:
            db.execute("UPDATE weekly_charges SET period=period-604800")
            db.execute("UPDATE brain_inbox SET wake='2000-01-01T00:00:00Z' WHERE event='job'")
        with host(root, True, configuration=config) as api:
            until(lambda: api("brain/history", conversationId="work")[0]["state"] == "handled")
            assert len(calls) == 2 and "budgetProgress" in str(calls[1])
            assert "saved" in str(calls[1]) and output.read_text() == "run\n"
            assert api("brain/budget")["usedTokens"] == 16


def deterministic_loop(root, cancel):
    from discovery import until
    from workflow_loops import body, start_loop
    from record_queries import records

    child = body()
    child["rows"][2]["value"]["value"] = 0
    child["rows"][2]["routes"][0]["to"] = "check"
    del child["rows"][3]
    config = configure(root, {}, tokens=0)
    path = Path(config["ORUX_LIMITS"])
    policy = json.loads(path.read_text())
    if not cancel:
        policy["activities"] = 25
    path.write_text(json.dumps(policy))
    with host(root, True, configuration=config) as api:
        _, run = start_loop(api, child)
        until(lambda: len(records(api, run, "children")) >= 2)
        if cancel:
            api("run/cancel", runId=run)
        until(lambda: api("run/get", runId=run)["state"] in ("failed", "cancelled"))
        result = api("run/get", runId=run)
        assert result["state"] == ("cancelled" if cancel else "failed"), result
        assert api("brain/budget")["requests"] == 0


if __name__ == "__main__":
    for cancel in (False, True):
        with tempfile.TemporaryDirectory() as folder:
            deterministic_loop(Path(folder), cancel)
    import sys
    import os
    for scenario in (exercise, window):
        with tempfile.TemporaryDirectory() as directory:
            scenario(Path(directory))
    if sys.platform == "linux" and os.getuid() != 0:
        with tempfile.TemporaryDirectory() as directory:
            resume(Path(directory))
