"""Check actual cognitive calls against one published coordinator without Shell."""
import json
import tempfile
import time
from pathlib import Path

from brain import provider, wait
from grants import client, scope
from cognition import send
from workflow_invocation import host, publish


def call(name, /, **args):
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
        assert before["contextWorkflow"] == after["contextWorkflow"]
        assert before["kind"] == after["kind"] == "Custom Agent"
        assert original["rows"][2]["value"] == updated["rows"][2]["value"]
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


def settlement(state):
    corrections = []
    calls = []

    def chat(request):
        messages = request["messages"]
        if messages[-1]["role"] == "tool":
            calls.append("tool")
            return dict(role="assistant", content='{"disposition":"handled","reply":"Bad","learning":[]}')
        turn = json.loads(messages[-1]["content"])
        if turn.get("stage") == "correction":
            assert not request.get("tools")
            corrections.append(turn["reason"])
            return dict(role="assistant", content="Fixed" if len(corrections) == 1 else '{"disposition":')
        if turn["eventId"] == "bad":
            return call("attend", contextId="release")
        return dict(role="assistant", content='{"disposition":"handled","reply":"Bad","procedure":{}}')

    with provider(state, chat=chat) as (config, _), host(state, True, configuration=config) as api:
        api("brain/setup", identity="Atlas", instructions="Review work.", model="check")
        result = send(api, "bad", "a", "Hello")
        assert result["reply"] == "Fixed", result
        api("brain/send", conversationId="a", eventId="invalid", text="Again")
        failure = wait(api, "a", "invalid", "failed")
        assert failure["reason"] == "invalid_brain_disposition", failure
        assert calls == ["tool"] and corrections == ["unexpected_field"] * 2, corrections


def pending(state):
    import sqlite3
    from workflow_invocation import state_directory
    turns = []

    def chat(request):
        turns.append(json.loads(request["messages"][-1]["content"]))
        return dict(role="assistant", content="OK")

    with provider(state, chat=chat) as (config, _):
        with host(state, True, configuration=config) as api:
            api("brain/setup", identity="Atlas", instructions="Review work.", model="check")
            run = send(api, "seed", "a", "Hello")["runId"]
        with sqlite3.connect(state_directory(state) / "orux.db") as db:
            def add(key, name, revision=1, links="[]"):
                if revision == 1:
                    db.execute("INSERT INTO documents(id,owner,run,name,revision,hash,personal) "
                               "VALUES(?,'local',?,?,1,'fixture',1)", (key, run, name))
                else:
                    db.execute("UPDATE documents SET revision=? WHERE id=?", (revision, key))
                db.execute("INSERT INTO document_versions(id,revision,version,payload,links) "
                           """VALUES(?,?,1,'{"scope":"local"}',?)""", (key, revision, links))
                db.execute("INSERT INTO learned_documents VALUES(?,?,'seed','[\"seed\"]','fixture')",
                           (key, revision))
            add("old", "orux.discovery")
            add("guide", "orux.knowledge")
            for i in range(127):
                add("spacer" + str(i), "orux.knowledge")
            add("linked", "orux.discovery")
            add("guide", "orux.knowledge", 2, '[{"Id":"linked","Kind":"supports"}]')
        with host(state, True, configuration=config) as api:
            send(api, "check", "b", "Review")
            assert [d["id"] for d in turns[-1]["discoveries"]] == ["old"], turns[-1]


def tool_budget(state):
    requests = []

    def chat(request):
        requests.append(request)
        if request.get("tools") and len(requests) <= 9:
            result = call("recall", query="task")
            result["tool_calls"][0]["id"] += str(len(requests))
            return result
        return dict(role="assistant", content="No more calls")

    with provider(state, chat=chat) as (config, _), host(state, True, configuration=config) as api:
        api("brain/setup", identity="Atlas", instructions="Review work.", model="check")
        item = send(api, "budget", "a", "Review")
        assert item["reply"] == "No more calls", item
        assert len(requests) == 10 and requests[8].get("tools")
        assert len(api("execution/tools", executionId=item["runId"])["items"]) == 9


def evaluation_integrity():
    import autonomous as probe
    from unittest.mock import patch

    docs = [dict(id="a1", revision=2, evidenceEvents=["first"]),
            dict(id="b2", revision=1, evidenceEvents=["second"])]
    topic = dict(topic="work", documents=docs)
    def request(value, *tools):
        return dict(messages=[dict(role="user", content=json.dumps(value)), *tools])

    trace = probe.Trace(False)
    with patch.object(probe, "scripted", return_value=dict(content="first and second")):
        trace.chat(request(topic))
    assert not any(d["cited"] for d in trace.comparisons[-1])
    conclusion = dict(finding="Both require explicit mode", links=[dict(id=d["id"]) for d in docs])
    turn = dict(eventId="job")
    result = dict(role="tool", tool_call_id="search", content=json.dumps(dict(
        documents=docs, finding="Choose z7710")))
    proposals = [dict(id=key, function=dict(name=name, arguments=json.dumps(args))) for
                 key, name, args in [("search", "recall", {}), ("run", "shell", dict(command="python3 pack.py auto"))]]
    with patch.object(probe, "scripted", side_effect=[dict(tool_calls=proposals),
                                                     probe.call("encode", **conclusion)]):
        trace.chat(request(turn))
        trace.chat(request(turn, result))
    def api(method, **_):
        if method == "brain/history":
            return [dict(state="handled", runId="job")]
        return dict(items=[])
    observed = trace.record(api, "job", "z7710")
    assert observed["available"] and not observed["retrieved"], observed
    assert probe.compared(trace.comparisons)
    mixed = dict(docs[0], evidenceEvents=["first", "second"])
    partial = dict(finding="One source", sources=["second"])
    assert not probe.compared([probe.citations([mixed, docs[1]], partial)])
    assert not any(e["tool"] == "consolidate" for e in trace.trace)


def onboarding(state):
    from operator_memory import rejected

    settings = dict(identity="Atlas", model="default", instructions="Coordinate reviews.")
    with host(state, True) as api:
        rejected("invalid_discovery", api, "brain/setup", discovery="false", **settings)
        rejected("invalid_template", api, "brain/setup", discovery=True,
                 template="sequential", **settings)
        assert not api("brain/status")["configured"]
        status = api("brain/setup", discovery=True, **settings)
        learning = api("brain/discovery")
        assert status["workflow"] == "orux-brain" and status["enabled"]
        assert learning["workflow"] == "orux-discovery" and not learning["paused"]
        assert learning["hourly"] == 24 and learning["intake"] == "automatic"
        api("brain/discovery-control", action="pause")
    with host(state, True) as api:
        rejected("brain_already_configured", api, "brain/setup", discovery=True, **settings)
        assert api("brain/status")["version"] == status["version"]
        assert api("brain/discovery")["version"] == learning["version"]
        assert api("brain/discovery")["paused"]


def restricted_discovery(state):
    from operator_memory import rejected
    from workflow_invocation import caller, row, route, typed_graph, ret

    with host(state, True) as api:
        api("brain/setup", identity="Atlas", instructions="Check.", model="default")
        active = api("brain/discovery-install")
        # Operators may publish ordinary record workflows. Discovery may not bind these grants.
        step = dict(row("write", "Agent records", "", [route("done", "Done", "result")]),
                    configuration=dict(method="obligations"),
                    value=dict(kind="literal", value="[]"))
        child = typed_graph("commit", [step, ret("result", "ports.write.done")])
        binding = "workflow:commit@" + publish(api, child)["basis"]
        for kind in ("Call workflow", "Managed Agent"):
            invoke, returns = caller(api, "start", kind, binding)
            name = "restricted-" + kind.split()[0].lower()
            version = publish(api, typed_graph(name, [invoke, *returns]))["basis"]
            rejected("unsafe_discovery_workflow", api, "brain/discovery-activate",
                     workflow=name, version=version)
            assert api("brain/discovery") == active


if __name__ == "__main__":
    evaluation_integrity()
    for test in (exercise, choices, interrupted_setup, onboarding, settlement, pending,
                 tool_budget, restricted_discovery):
        with tempfile.TemporaryDirectory() as folder:
            test(Path(folder))
