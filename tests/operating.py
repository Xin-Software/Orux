"""Exercise soft admission against real coordinator, Discovery and delegated work."""
import json
import tempfile
import time
from pathlib import Path

from brain import provider, wait
from callable_brain import call
from discovery import until
from grants import client, scope, rejected
from weekly import configure
from workflow_invocation import host, publish, finish, ref, row, route, ret, typed_graph


def delegate(api):
    agent = dict(row("check", "Managed Agent", "", [route("done", "Done", "ret")]),
                 model="check", value=ref("ports.entry.done"))
    child = typed_graph("inspect", [agent, ret("ret", "ports.check.done")],
                        grants=["model/check"])
    binding = "workflow:inspect@" + publish(api, child)["basis"]
    launch = dict(row("launch", "Delegate workflow", "", [route("done", "Accepted", "ret")]),
                  tools=[binding], value=ref("ports.entry.done"))
    publish(api, typed_graph("parent", [launch, ret("ret", "ports.launch.done")],
                             grants=["workflow/inspect"]))
    def start(key):
        parent = api("run/submit", workflow="parent", input={"value": "inspect"},
                     idempotencyKey=key)["runId"]
        child = json.loads(finish(api, parent)["result"])["runId"]
        until(lambda: api("run/get", runId=child).get("reason") == "operating_allowance_exhausted")
        return child
    cancelled = start("cancel")
    api("run/cancel", runId=cancelled)
    finish(api, cancelled, "cancelled")
    return start("resume")


def exercise(root):
    calls = []
    def chat(request):
        calls.append(request)
        if len(calls) == 1:
            return call("attend", contextId="fixture")
        if len(calls) == 2:
            assert request["tools"]
            assert "Activation effort so far:" not in str(request["messages"])
            return call("progress")
        if len(calls) == 3:
            value = json.loads(request["messages"][-1]["content"])["value"]
            assert "overdrawnTokens" not in json.loads(value)
            assert json.loads(value)["progress"]["usage"]["calls"] == 2
            assert "allowance" not in str(request["messages"])
            assert "Activation effort so far:" not in str(request["messages"])
        return dict(role="assistant", content="Done")

    with provider(root, chat=chat) as (base, _):
        path = Path(base["ORUX_MODEL_PROFILES"])
        models = json.loads(path.read_text())
        models[0]["Workflows"].append("inspect")
        path.write_text(json.dumps(models))
        config = configure(root, base, tokens=None, gbp=None, operatingTokens=16)
        with host(root, True, configuration=config) as api:
            setup = api("brain/setup", model="check", identity="Engineer", instructions="Work.")
            api("brain/discovery-install", intake="automatic")
            api("brain/discovery-control", action="resume")
            api("brain/send", eventId="first", conversationId="a", text="Repair")
            first = wait(api, "a", "first")
            assert first["reply"] == "Done" and len(calls) == 3
            assert api("brain/budget")["overdrawnTokens"] == 32
            item, = api("brain/discovery")["items"]
            assert item["state"] == "pending"
            grant = api("token/create", scopes=[scope("brain/send", "feed")],
                        expiresAt=int(time.time()) + 180, brainVersion=setup["version"], maxInputs=3)
            with client(api, grant["token"]) as user:
                data = dict(conversationId="feed", text="Build failed")
                user("brain/send", eventId="report", **data)
                user("brain/send", eventId="report", **data)
                rejected("duplicate_pending_message", user, "brain/send", eventId="again", **data)
            api("brain/send", eventId="second", conversationId="a", text="Follow up")
            until(lambda: api("brain/budget")["held"]["stimuli"] == 2)
            api("brain/promise", id="timed", sourceEventId="first", promise=dict(
                objective="Notify owner", criteria="Send status", reviewAt="2020-01-01T00:00:00Z"))
            until(lambda: api("brain/budget")["held"]["reviewsAtRisk"] == 1)
            child = delegate(api)
            assert api("brain/budget")["held"]["executions"] == 1
            assert len(calls) == 3
        config = configure(root, base, tokens=None, gbp=None, operatingTokens=100000)
        with host(root, True, configuration=config) as api:
            finish(api, child)
            wait(api, "a", "second")
            until(lambda: api("brain/discovery")["items"][0]["state"] == "done")
            assert wait(api, "a", "first")["runId"] == first["runId"]
            until(lambda: api("brain/budget")["usedTokens"] == 8 * 16)
            assert len(calls) == 8
            assert api("brain/promises", id="timed")[0]["state"] == "delivered"
            assert str(calls).index("Notify owner") < str(calls).index("Follow up")
            assert sum(c["stimulus"] == "event:first" for c in api("brain/charges")["items"]) == 3
            assert "Follow up" in str(calls).split("Build failed")[0]
            print("Operating admission, hold, cancellation, source protection and resumption passed.")


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        exercise(Path(folder))
