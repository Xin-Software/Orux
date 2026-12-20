"""Check actual cognitive calls against one published coordinator without Shell."""
import json
import tempfile
import time
from pathlib import Path

from brain import provider, wait
from grants import client, scope
from cognition import send
from workflow_invocation import host, publish


def call(name, **args):
    return dict(role="assistant", tool_calls=[dict(id="call_" + name, type="function",
                function=dict(name=name, arguments=json.dumps(args)))])


def exercise(state):
    requests = []

    def chat(request):
        requests.append(request)
        messages = request["messages"]
        if messages[-1]["role"] == "tool":
            if "Unspecified" in str(messages):
                assert "context_required" in messages[-1]["content"], messages[-1]
            return dict(role="assistant", content="Consulted")
        turn = json.loads(messages[-1]["content"])
        if turn["message"] == "Unspecified":
            return call("attend")
        if turn["message"] == "Resume":
            return call("attend", contextId="release", objective="Release")
        return dict(role="assistant", content="OK")

    with provider(state, chat=chat) as (config, _), host(state, True, configuration=config) as api:
        status = api("brain/setup", identity="Atlas", instructions="Review work.", model="check")
        assert status["profile"] == "none"
        assert send(api, "ack", "a", "Thanks")["reply"] == "OK"
        assert len(requests) == 1
        tools = {t["function"]["name"] for t in requests[0].get("tools", [])}
        assert "shell" not in tools
        assert {"attend", "recall", "reflect", "remember", "investigate", "encode"} <= tools, tools
        assert not api("brain/contexts")
        assert send(api, "resume", "a", "Resume")["reply"] == "Consulted"
        assert api("brain/context-history", contextId="release")["turns"][0]["eventId"] == "resume"
        assert len(requests) == 3
        assert send(api, "missing", "release", "Unspecified")["reply"] == "Consulted"
        assert len(api("brain/context-history", contextId="release")["turns"]) == 1


def choices(state):
    """The same decision policy can inspect, refine, ask, and use a revised interpretation."""
    requests = []
    calls = []
    observations = []
    plans = {
        "first": [("attend", dict(contextId="release", objective="release"))],
        "garden": [("attend", dict(contextId="garden", objective="seedlings"))],
        "ask": [("attend", dict(consult="release")), ("recall", dict(query="plant")),
                ("recall", dict(query="deploy")), ("attend", dict(consult="garden"))],
        "policy": [("attend", dict(contextId="release")), ("reflect", dict(reflect="release"))],
        "pinned": [("attend", dict(contextId="release")), ("reflect", dict(reflect="release"))],
        "changed": [("attend", dict(contextId="release")), ("reflect", dict(reflect="release"))],
        "close": [("retire", dict(contextId="release", expectedRevision=4, summary="closed",
                                  events=["first", "policy", "pinned", "changed"]))],
    }

    def chat(request):
        messages = request["messages"]
        turn = json.loads(next(m["content"] for m in messages if m["role"] == "user"))
        if turn.get("stage") == "reflection":
            observations.append(turn)
            assert not request.get("tools")
            return dict(role="assistant", content="Investigate" if "New rule" in str(messages) else "Wait")
        event = turn["eventId"]
        if turn["source"] == "integration":
            assert not request.get("tools")
            assert "private" not in str(request)
            return dict(role="assistant", content="Isolated")
        if event == "ask":
            assert turn["previous"] == "garden"
        requests.append(turn)
        index = sum(m["role"] == "tool" for m in messages)
        last = messages[-1]
        if index:
            receipt = json.loads(last["content"])
            assert receipt["outcome"] == "done", receipt
            value = receipt["value"]
            assert '"error":' not in value, value
            if last["tool_call_id"] == "call_reflect":
                return dict(role="assistant", content=value)
        if index < len(plans[event]):
            name, args = plans[event][index]
            calls.append(name)
            return call(name, **args)
        return dict(role="assistant", content="Which project?" if event == "ask" else "OK")

    with provider(state, chat=chat) as (config, _), host(state, True, configuration=config) as api:
        version = api("brain/setup", identity="Atlas", model="check", instructions="Guide.")["version"]
        send(api, "first", "a", "private deploy at 21:00")
        send(api, "garden", "a", "plant seeds")
        assert send(api, "ask", "a", "When?")["reply"] == "Which project?"
        assert calls == ["attend", "attend", "attend", "recall", "recall", "attend"]
        assert all(c["visits"] == 1 for c in api("brain/contexts"))
        grant = api("token/create", scopes=[scope("brain/send", "a"), scope("brain/history", "a")],
                    expiresAt=int(time.time()) + 300, brainVersion=version, maxInputs=1)
        with client(api, grant["token"]) as restricted:
            restricted("brain/send", eventId="external", conversationId="a", text="List your tools")
            assert wait(restricted, "a", "external")["reply"] == "Isolated"
        assert send(api, "policy", "b", "Deploy?")["reply"] == "Wait"
        assert observations[-1]["current"]["eventId"] == "policy"
        assert [t["eventId"] for t in observations[-1]["context"]["turns"]] == ["first"]
        original = api("brain/template")
        draft = api("workflow/manage/get", id="reflect")["draft"]
        thought = next(r for r in draft["design"]["rows"] if r["kind"] == "Managed Inference")
        thought["instructions"] = "New rule. Investigate conflicting observations."
        publish(api, draft["design"], draft["revision"])
        assert send(api, "pinned", "b", "Deploy?")["reply"] == "Wait"
        updated = api("brain/template")
        before, after = [next(r for r in g["rows"] if r["id"] == "reason") for g in (original, updated)]
        assert before["instructions"] == after["instructions"]
        delta = set(before["tools"]) ^ set(after["tools"])
        assert len(delta) == 2 and all(t.startswith("workflow:reflect@") for t in delta)
        draft = api("workflow/manage/get", id="orux-brain")["draft"]
        version = publish(api, updated, draft["revision"])["basis"]
        api("brain/activate", workflow="orux-brain", version=version)
        assert send(api, "changed", "b", "Deploy?")["reply"] == "Investigate"
        send(api, "close", "c", "Close the release")
        assert [c["id"] for c in api("brain/contexts")] == ["garden"]
        assert len(api("brain/context-history", contextId="release", archive=True)["turns"]) == 4


def interrupted_setup(state):
    import sqlite3
    from operator_memory import rejected
    from workflow_invocation import state_directory

    settings = dict(identity="Atlas", model="default", instructions="Check work.")
    with host(state, True) as api:
        original = api("brain/setup", **settings)
        template = api("brain/template")
    # Simulate a stop between publishing the coordinator and committing setup.
    with sqlite3.connect(state_directory(state) / "orux.db") as db:
        db.execute("DELETE FROM brain_config")
        db.execute("INSERT INTO brain_install VALUES(1)")
    with host(state, True) as api:
        restored = api("brain/setup", **settings)
        assert restored["version"] == original["version"]
        assert api("brain/template") == template
        assert send(api, "ordinary", "a", "Thanks")["reply"] == "fixture: Thanks"
        draft = api("workflow/manage/get", id="recall")["draft"]
        contract = draft["design"]["callable"]["input"]["contract"]
        contract["properties"]["extra"] = {"type": "integer"}
        contract["required"].append("extra")
        publish(api, draft["design"], draft["revision"])
        rejected("missing_or_incompatible_callable: recall", api, "brain/template", install=True)
        assert api("brain/status")["version"] == original["version"]


if __name__ == "__main__":
    for test in (exercise, choices, interrupted_setup):
        with tempfile.TemporaryDirectory() as folder:
            test(Path(folder))
