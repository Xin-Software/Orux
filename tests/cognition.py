"""Observe the evidence actually delivered to independent reasoning activities."""
import json
import tempfile
import time
from pathlib import Path

from brain import provider, wait
from workflow_invocation import host, publish


def send(api, event, thread, message):
    api("brain/send", eventId=event, conversationId=thread, text=message)
    return wait(api, thread, event)


def subjects(state):
    decisions = []

    def respond(turn):
        if turn.get("stage") == "attention":
            assert any(c["id"] == "release" for c in turn["contexts"])
            context = "garden" if "seed" in turn["message"] else "release"
            return json.dumps(dict(contextId=context, objective=context, query="compiler"))
        decisions.append(turn)
        return "Understood"

    with provider(state, respond=respond) as (config, requests), host(
            state, True, configuration=config) as api:
        api("brain/setup", identity="Atlas", instructions="Coordinate.", model="check")
        send(api, "first", "release", "compiler regression on ARM")
        send(api, "second", "release", "plant seeds")
        send(api, "third", "other", "verify the compiler patch")
        assert [d["history"]["id"] for d in decisions] == ["release", "garden", "release"]
        assert not decisions[1]["history"]["turns"]
        assert [t["EventId"] for t in decisions[2]["history"]["turns"]] == ["first"]
        assert decisions[2]["replyTo"] == "other"
        before = len(requests)
        time.sleep(1)
        assert len(requests) == before


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        subjects(Path(folder))


def consolidation(state):
    observed = []
    key = "the import passes without the legacy library"
    discovery = dict(name="compatibility", version=1, payload={"finding": key})
    discovery["definition"] = dict(name="compatibility", version=1, schema=dict(
        type="object", properties={"finding": {"type": "string"}}, required=["finding"]))

    def respond(turn):
        if turn.get("stage") == "attention":
            return '{"contextId":"build","query":"legacy library"}'
        if turn.get("stage") == "reflection":
            context = turn["context"]
            assert key in context["turns"][0]["message"]
            return json.dumps(dict(contextId="build", expectedRevision=context["revision"],
                events=["observation"], level="condensed", summary="Remove obsolete prerequisite",
                learning=[discovery]))
        observed.append(turn)
        if turn["message"] == "Compare results":
            return json.dumps(dict(disposition="handled", reply="Recorded", reflect="build"))
        return "Checked"

    with provider(state, respond=respond) as (config, _), host(state, True, configuration=config) as api:
        api("brain/setup", identity="Atlas", instructions="Review test results.", model="check")
        send(api, "observation", "build", "Expected failure. " + "x" * 600 + key + "x" * 600)
        send(api, "reflect", "build", "Compare results")
        result = send(api, "query", "other", "Check compatibility")
        assert observed[-1]["history"]["cue"] == "Remove obsolete prerequisite"
        assert observed[-1]["documents"][0]["evidence"] == {"finding": key}
        assert result["sources"][0]["documentId"] == observed[-1]["documents"][0]["id"]
        assert api("brain/context-history", contextId="build")["turns"][0]["evaluated"]


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        consolidation(Path(folder))


def backlog(state):
    from grants import client, scope
    from threading import Event

    started, resume = Event(), Event()
    observed = Event()
    captured = []

    def respond(turn):
        if turn["message"] == "hold":
            started.set()
            assert resume.wait(25)
        if turn["message"] == "check":
            captured.append(turn["history"])
            observed.set()
        return "Received"

    with provider(state, respond=respond) as (configuration, _), host(
            state, True, configuration=configuration) as api:
        status = api("brain/setup", identity="Atlas", instructions="Read.", model="check")
        grant = api("token/create", scopes=[scope("brain/send", "feed"), scope("brain/history", "feed")],
                    expiresAt=int(time.time()) + 300, maxInputs=40, brainVersion=status["version"])
        with client(api, grant["token"]) as sender:
            send(sender, "one", "feed", "retain")
            api("brain/send", eventId="hold", conversationId="operator", text="hold")
            try:
                assert started.wait(12)
                sender("brain/send", eventId="check", conversationId="feed", text="check")
                for i in range(33):
                    sender("brain/send", eventId=str(i), conversationId="feed", text="pending")
            finally:
                resume.set()
            assert observed.wait(15)
            assert captured == [[dict(message="retain", reply="Received")]]


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        backlog(Path(folder))


def alternative(state):
    from workflow_invocation import typed_graph, caller, ret, row, route, text
    from operator_memory import rejected

    with host(state, True) as api:
        api("brain/setup", identity="Atlas", instructions="Review.", model="default")
        send(api, "before", "core", "The baseline is Q17")
        request = json.dumps(dict(contextId="core", query="baseline"))
        select = dict(row("choose", "Agent records", "", [route("done", "Done", "result")]),
                      configuration=dict(method="recall"), value=dict(kind="literal", value=request))
        worker = typed_graph("choose", [select, ret("result", "ports.choose.done")])
        binding = "workflow:choose@" + publish(api, worker)["basis"]
        call, returns = caller(api, "pick", "Call workflow", binding)
        changed = publish(api, typed_graph("fixed", [call, *returns]))
        api("brain/activate", workflow="fixed", version=changed["basis"])
        reply = send(api, "after", "independent", "What baseline?")["reply"]
        assert "Q17" in reply
        assert api("brain/contexts")[0]["id"] == "core"
        blocked = typed_graph("pause", [text("ask", "done"), ret("done", "ports.ask.done")])
        binding = "workflow:pause@" + publish(api, blocked)["basis"]
        call, returns = caller(api, "pick", "Call workflow", binding)
        unsafe = publish(api, typed_graph("blocked", [call, *returns]))
        rejected("incompatible_brain", api, "brain/activate",
                 workflow="blocked", version=unsafe["basis"])
        assert api("brain/status")["workflow"] == "fixed"


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        alternative(Path(folder))


def stateless(state):
    from workflow_invocation import typed_graph, ret, row, route

    with host(state, True) as api:
        api("brain/setup", identity="Atlas", instructions="Review.", model="default")
        send(api, "before", "a", "A private fact")
        reply = dict(row("answer", "Format text", "", [route("done", "Done", "end")]),
                     value=dict(kind="template", value="Received {{ports.entry.done}}"))
        draft = publish(api, typed_graph("stateless", [reply, ret("end", "ports.answer.done")]))
        api("brain/activate", workflow="stateless", version=draft["basis"])
        result = send(api, "after", "b", "New inquiry")
        assert "New inquiry" in result["reply"] and "private fact" not in result["reply"]
        assert [c["id"] for c in api("brain/contexts")] == ["a"]
        api("brain/restore", target="default")
        assert "private fact" in send(api, "return", "a", "Continue")["reply"]


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        stateless(Path(folder))


def rollback(state):
    """A bad payload must roll back the type, the cue and the observation checkpoint."""
    valid = False

    def respond(turn):
        if turn.get("stage") == "attention":
            return "{}"
        if turn.get("stage") == "reflection":
            page = turn["context"]
            assert [t["eventId"] for t in page["turns"]] == ["original"]
            assert not page["cue"]
            definition = dict(name="driver", version=1, schema=dict(type="object",
                properties={"fix": dict(type="string")}, required=["fix"]))
            return json.dumps(dict(contextId="test", expectedRevision=page["revision"],
                events=["original"], summary="Update the driver", level="condensed", learning=[
                    dict(name="driver", version=1, definition=definition,
                         payload=dict(fix="driver update" if valid else 42))]))
        if turn["message"] == "Reconsider":
            return json.dumps(dict(disposition="handled", reply="Checked", reflect="test"))
        return "Recorded"

    with provider(state, respond=respond) as (config, _):
        with host(state, True, configuration=config) as api:
            api("brain/setup", identity="Atlas", instructions="Evaluate.", model="check")
            send(api, "original", "test", "The driver upgrade fixed it.")
            api("brain/send", eventId="bad", conversationId="test", text="Reconsider")
            wait(api, "test", "bad", "failed")
        valid = True
        with host(state, True, configuration=config) as api:
            assert api("brain/contexts")[0]["pending"] == 1
            send(api, "good", "test", "Reconsider")
            assert len(api("document/search", query="driver")["items"]) == 1
            assert api("brain/contexts")[0]["cue"] == "Update the driver"


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        rollback(Path(folder))


def replay(state):
    from workflow_invocation import typed_graph, ret, row, route
    with host(state, True) as api:
        api("brain/setup", identity="Atlas", instructions="Review.", model="default")
        definition = dict(name="incident", version=1, schema=dict(type="object",
            properties={"signal": dict(type="string")}, required=["signal"]))
        edit = dict(name="incident", version=1, definition=definition,
                    payload=dict(signal="Divergence"))
        def record(key, to):
            return dict(row(key, "Agent records", "", [route("done", "Done", to)]),
                        configuration=dict(method="save"),
                        value=dict(kind="literal", value=json.dumps([edit])))
        worker = typed_graph("repeat", [record("save", "retry"), record("retry", "done"),
                                        ret("done", "ports.retry.done")])
        draft = publish(api, worker)
        api("brain/activate", workflow="repeat", version=draft["basis"])
        result = send(api, "evidence", "build", "unusual")
        observation, = api("document/search", query="Divergence")["items"]
        assert observation["evidenceEvents"] == ["evidence"]
        assert observation["id"] == json.loads(result["reply"])[0]["id"]


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        replay(Path(folder))


def pressure(state):
    def respond(turn):
        if turn.get("stage") == "attention":
            choice = dict(contextId=turn["conversationId"])
            if turn["count"] == turn["limits"]["contexts"]:
                assert any(c["id"] == "temporary" and c["pending"] == 1 for c in turn["contexts"])
                choice["reflect"] = "temporary"
            return json.dumps(choice)
        if turn.get("stage") == "reflection":
            page = turn["context"]
            assert page["id"] == "temporary" and page["turns"][0]["message"] == "All complete"
            return json.dumps(dict(contextId=page["id"], expectedRevision=page["revision"],
                level="retired", events=["second"], summary="Completed", learning=[]))
        if turn.get("suggestedReflection"):
            return json.dumps(dict(disposition="handled", reply="Move on",
                                   reflect=turn["suggestedReflection"]))
        return "Done"

    with provider(state, respond=respond) as (config, _), host(state, True, configuration=config) as api:
        api("brain/setup", identity="Atlas", instructions="Protect critical work.", model="check")
        api("brain/limits", contexts=2, detailBytes=32768)
        send(api, "first", "important", "Key project")
        send(api, "second", "temporary", "All complete")
        send(api, "third", "new", "Start next project")
        assert [c["id"] for c in api("brain/contexts")] == ["new", "important"]
        archived, = api("brain/context-history", contextId="temporary", archive=True)["turns"]
        assert archived["archived"] and archived["evaluated"]


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        pressure(Path(folder))
