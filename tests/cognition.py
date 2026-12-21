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
        api("brain/setup", template="sequential", identity="Atlas", instructions="Coordinate.", model="check")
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
        api("brain/setup", template="sequential", identity="Atlas", instructions="Review test results.", model="check")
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
    import sqlite3
    from grants import client, rejected, scope
    from threading import Event
    from workflow_invocation import state_directory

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
        status = api("brain/setup", template="sequential", identity="Atlas", instructions="Read.", model="check")
        grant = api("token/create", scopes=[scope("brain/send", "feed"), scope("brain/history", "feed")],
                    expiresAt=int(time.time()) + 300, maxInputs=40, brainVersion=status["version"])
        with client(api, grant["token"]) as sender:
            send(sender, "one", "feed", "retain")
            api("brain/send", eventId="hold", conversationId="operator", text="hold")
            try:
                assert started.wait(12)
                sender("brain/send", eventId="check", conversationId="feed", text="check")
                rejected("duplicate_pending_message", sender, "brain/send",
                         eventId="duplicate", conversationId="feed", text="check")
                for i in range(15):
                    sender("brain/send", eventId=str(i), conversationId="feed", text=f"pending {i}")
                rejected("integration_backpressure", sender, "brain/send",
                         eventId="overflow", conversationId="feed", text="overflow")
                # Older installations could have more than one full history page pending.
                with sqlite3.connect(state_directory(state) / "orux.db") as db:
                    db.executemany("""
                        INSERT INTO brain_inbox(event,thread,message,remember,created)
                        SELECT event || ?,thread,'pending',remember,created
                        FROM brain_inbox WHERE message='check' AND state='queued'
                    """, [(str(i),) for i in range(18)])
                    assert db.total_changes == 18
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
        api("brain/setup", template="sequential", identity="Atlas", instructions="Review.", model="default")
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
        api("brain/setup", template="sequential", identity="Atlas", instructions="Review.", model="default")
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
            events = [t["eventId"] for t in page["turns"]]
            assert events == (["original", "bad"] if valid else ["original"])
            assert not page["cue"]
            definition = dict(name="driver", version=1, schema=dict(type="object",
                properties={"fix": dict(type="string")}, required=["fix"]))
            return json.dumps(dict(contextId="test", expectedRevision=page["revision"],
                events=events, summary="Update the driver", level="condensed", learning=[
                    dict(name="driver", version=1, definition=definition,
                         payload=dict(fix="driver update" if valid else 42))]))
        if turn["message"] == "Reconsider":
            decision = dict(disposition="handled", reply="Checked", reflect="test")
            if not valid:
                decision["obligations"] = [dict(id="audit", kind="intention", objective="Review",
                    criteria="Inspect logs", reviewAt="2099-01-01T00:00:00Z")]
            return json.dumps(decision)
        return "Recorded"

    with provider(state, respond=respond) as (config, _):
        with host(state, True, configuration=config) as api:
            api("brain/setup", template="sequential", identity="Atlas", instructions="Evaluate.", model="check")
            send(api, "original", "test", "The driver upgrade fixed it.")
            api("brain/send", eventId="bad", conversationId="test", text="Reconsider")
            assert wait(api, "test", "bad")["reply"] == "Checked"
        valid = True
        with host(state, True, configuration=config) as api:
            assert api("brain/contexts")[0]["pending"] == 2
            assert api("brain/promises", id="audit")[0]["state"] == "open"
            assert not api("document/search", query="driver")["items"]
            send(api, "good", "test", "Reconsider")
            assert len(api("document/search", query="driver")["items"]) == 1
            assert api("brain/contexts")[0]["cue"] == "Update the driver"


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        rollback(Path(folder))


def replay(state):
    from workflow_invocation import typed_graph, ret, row, route
    with host(state, True) as api:
        api("brain/setup", template="sequential", identity="Atlas", instructions="Review.", model="default")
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
            assert turn["current"] is None and turn["explanation"] is None
            assert [t["eventId"] for t in turn["observations"]["items"]] == ["second"]
            assert page["id"] == "temporary" and page["turns"][0]["message"] == "All complete"
            return json.dumps(dict(contextId=page["id"], expectedRevision=page["revision"],
                level="retired", events=["second"], summary="Completed", learning=[]))
        if turn.get("suggestedReflection"):
            return json.dumps(dict(disposition="handled", reply="Move on",
                                   reflect=turn["suggestedReflection"]))
        return "Done"

    with provider(state, respond=respond) as (config, _), host(state, True, configuration=config) as api:
        api("brain/setup", template="sequential", identity="Atlas", instructions="Protect critical work.", model="check")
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


def optional_failure(state, conflict=False):
    """Never rerun the decision when compaction requires operator assistance."""
    from threading import Event
    waiting, release = Event(), Event()
    attempts = []

    def respond(turn):
        if turn.get("stage") == "attention":
            return json.dumps(dict(contextId=turn["conversationId"]))
        if turn.get("stage") == "reflection":
            attempts.append(turn["context"]["revision"])
            if len(attempts) == 2:
                waiting.set()
                assert release.wait(12)
                return json.dumps(dict(contextId="old", expectedRevision=attempts[-1],
                    level="condensed", events=["first"], summary="stale", learning=[]))
            return "Malformed reflection"
        if turn["message"] == "Begin":
            return "Started"
        action = dict(disposition="handled", reply="Decision", reflect="old")
        if turn["eventId"] == "third":
            action["obligations"] = [dict(id="report", kind="intention", objective="Check",
                                         criteria="Ready", eventId="result")]
        return json.dumps(action)

    with provider(state, respond=respond) as (config, requests):
        with host(state, True, configuration=config) as api:
            api("brain/setup", template="sequential", identity="Atlas", instructions="Test.", model="check")
            send(api, "first", "old", "Begin")
            assert send(api, "one", "other", "Review")["reply"] == "Decision"
            api("brain/send", eventId="two", conversationId="other", text="Recheck")
            try:
                assert waiting.wait(12)
                api("brain/compact", contextId="old", expectedRevision=attempts[-1])
            finally:
                release.set()
            assert wait(api, "other", "two")["reply"] == "Decision"
            api("brain/limits", contexts=2, detailBytes=8192)
            api("brain/send", eventId="third", conversationId="new", text="Add subject")
            held = wait(api, "new", "third", "deferred")
            assert held["reason"] == "attention_capacity"
            assert not api("brain/context-history", contextId="old")["turns"][0]["evaluated"]
        count = len(requests)
        with host(state, True, configuration=config) as api:
            if conflict:
                api("brain/promise", id="report", sourceEventId="first",
                    promise=dict(objective="Reserve", criteria="Done", eventId="later"))
            api("brain/limits", contexts=3, detailBytes=8192)
            if conflict:
                assert send(api, "unrelated", "other", "Begin")["reply"] == "Started"
                failed = wait(api, "new", "third", "failed")
                assert failed["reason"] == "idempotency_conflict"
                return
            for _ in range(100):
                item, = api("brain/history", conversationId="new")
                if item["state"] == "handled":
                    break
                time.sleep(.05)
            assert item["reply"] == "Decision" and item["runId"] == held["runId"], item
            assert api("brain/status")["enabled"]
            time.sleep(.5)
            assert len(attempts) == 3 and len(requests) == count


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        optional_failure(Path(folder))
    with tempfile.TemporaryDirectory() as folder:
        optional_failure(Path(folder), conflict=True)


def interrupted_reflection(state):
    from threading import Event
    started, release = Event(), Event()

    def respond(turn):
        if turn.get("stage") == "attention":
            return "{}"
        if turn.get("stage") == "reflection":
            started.set()
            release.wait(20)
            return "{}"
        if turn["eventId"] == "reflect":
            return json.dumps(dict(disposition="handled", reply="Agreed", reflect="work",
                obligations=[dict(id="check", kind="intention", objective="Verify",
                                  criteria="Complete", eventId="later")]))
        return "Noted"

    with provider(state, respond=respond) as (config, messages):
        try:
            with host(state, True, configuration=config) as api:
                api("brain/setup", template="sequential", identity="Atlas", instructions="Test.", model="check")
                send(api, "first", "work", "Initial detail")
                api("brain/send", eventId="reflect", conversationId="work", text="Consider")
                assert started.wait(12)
                # Leaving host kills the service with the optional provider request in flight.
        finally:
            release.set()
        count = len(messages)
        with host(state, True, configuration=config) as api:
            reply = wait(api, "work", "reflect")
            assert reply["reply"] == "Agreed"
            assert api("brain/promises", id="check")[0]["state"] == "open"
            assert api("brain/contexts")[0]["pending"] == 2
            assert len(messages) == count
            assert send(api, "continue", "work", "Continue")["reply"] == "Noted"


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        interrupted_reflection(Path(folder))


def adopt_template(state, previous):
    """An operator can upgrade the graph without replacing the installed recovery revision."""
    def chat(request):
        last = request["messages"][-1]
        if last["role"] == "tool":
            return dict(role="assistant", content=last["content"])
        turn = json.loads(last["content"])
        if turn.get("stage") == "attention":
            return dict(role="assistant", content="{}")
        if turn["eventId"] == "switch":
            from callable_brain import call
            return call("attend", contextId="initial")
        return dict(role="assistant", content="observed " + str(turn.get("history")))

    with provider(state, chat=chat) as (config, _):
        upgrade_coordinator(state, previous, config)


def upgrade_coordinator(state, previous, config):
    with host(state, True, binary=previous, configuration=config) as api:
        original = api("brain/setup", identity="Atlas", instructions="Remember", model="check")
        draft = api("workflow/manage/get", id="orux-brain")["draft"]
        design = dict(draft["design"], title="Local coordinator")
        edited = publish(api, design, draft["revision"])
        api("brain/activate", workflow="orux-brain", version=edited["basis"])
        send(api, "before", "initial", "retained data")
    with host(state, True, configuration=config) as api:
        assert api("brain/status")["version"] == edited["basis"]
        assert "retained data" in send(api, "after", "initial", "describe")["reply"]
        draft = api("workflow/manage/get", id="orux-brain")["draft"]
        assert draft["design"]["title"] == "Local coordinator"
        template = api("brain/template", install=True)
        template["title"] = draft["design"]["title"]
        new = publish(api, template, draft["revision"])
        assert api("brain/status")["version"] == edited["basis"]
        api("brain/activate", workflow="orux-brain", version=new["basis"])
        assert "describe" in send(api, "switch", "initial", "persisted")["reply"]
        assert api("brain/restore", target="default")["version"] == original["version"]
        assert "persisted" in send(api, "back", "initial", "again")["reply"]


if __name__ == "__main__":
    import os

    if binary := os.environ.get("ORUX_PREVIOUS_AI"):
        with tempfile.TemporaryDirectory() as folder:
            adopt_template(Path(folder), Path(binary).resolve())


def reflect_current(state):
    reflections = []
    later = []

    def respond(turn):
        if turn.get("stage") == "attention":
            if turn["eventId"] == "omit":
                return '{"contextId":"deployment","retain":false}'
            return "{}"
        if turn.get("stage") == "reflection":
            reflections.append(turn)
            page = turn["context"]
            if turn["current"] is None:
                return "No summary"
            event = turn["current"]["eventId"]
            discovery = dict(name="schedule", version=1, payload={"day": "Wednesday"},
                definition=dict(name="schedule", version=1, schema=dict(type="object",
                    properties={"day": {"type": "string"}}, required=["day"])))
            return json.dumps(dict(contextId="deployment", expectedRevision=page["revision"],
                events=[event], level="retired" if event == "correct" else "condensed",
                summary=turn["current"]["message"], learning=[discovery] if event == "correct" else []))
        if turn["eventId"] == "new":
            later.append(turn["history"])
            return "Ready"
        decision = dict(disposition="handled", reply="Agreed", reflect="deployment")
        if turn["eventId"] == "correct":
            decision["obligations"] = [dict(id="deploy", kind="intention", objective="Deploy",
                criteria="Check result", reviewAt="2099-01-01T00:00:00Z")]
        return json.dumps(decision)

    with provider(state, respond=respond) as (config, _):
        with host(state, True, configuration=config) as api:
            api("brain/setup", template="sequential", identity="Atlas", instructions="Coordinate.", model="check")
            send(api, "first", "deployment", "Deploy Friday")
            assert reflections and reflections[0]["current"]["proposedReply"] == "Agreed"
            assert reflections[0]["context"]["revision"] == 0
            assert api("brain/contexts")[0]["pending"] == 0
            send(api, "correct", "deployment", "Correction. Deploy Wednesday")
            assert reflections[-1]["context"]["turns"] == []
            assert reflections[-1]["current"]["message"] == "Correction. Deploy Wednesday"
            assert not api("brain/contexts")
        with host(state, True, configuration=config) as api:
            archive = api("brain/context-history", contextId="deployment", archive=True)
            assert archive["cue"] == "Correction. Deploy Wednesday"
            assert [t["eventId"] for t in archive["turns"]] == ["first", "correct"]
            assert all(t["archived"] and t["evaluated"] for t in archive["turns"])
            lesson, = api("document/search", query="Wednesday")["items"]
            assert lesson["evidenceEvents"] == ["correct"]
            assert api("brain/promises", id="deploy")[0]["state"] == "open"
            send(api, "new", "deployment", "Plant tomatoes")
            assert not later[-1]["turns"] and not later[-1]["cue"]
            send(api, "omit", "deployment", "Discard private note")
            assert reflections[-1]["current"] is None
            assert "Discard private note" not in json.dumps(reflections[-1])
            retained = api("brain/context-history", contextId="deployment")["turns"]
            assert [t["eventId"] for t in retained] == ["new"]


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        reflect_current(Path(folder))


def operational_evidence(state, oversized=False):
    import pwd
    import os

    reflections = []
    attempts = ["echo wrong-format; exit 1", "echo wrong-region; exit 2",
                "echo corrected-region-north; printf '%03000d' 1"]

    if oversized:
        attempts = ["python3 -c 'print(chr(9731)*1500)'"] * 3 + ["echo repaired"]

    def chat(request):
        messages = request["messages"]
        if messages[-1]["role"] != "tool":
            turn = json.loads(messages[-1]["content"])
            if turn.get("stage") == "attention":
                return dict(role="assistant", content="{}")
            if turn.get("stage") == "reflection":
                reflections.append(turn)
                return dict(role="assistant", content="invalid")
            if turn["eventId"] == "private":
                return dict(role="assistant", content="Unrelated")
            if turn["eventId"] == "after":
                return dict(role="assistant", content=json.dumps(dict(
                    disposition="handled", reply="Checking", reflect="job")))
        index = sum(m["role"] == "tool" for m in messages)
        if index == len(attempts):
            return dict(role="assistant", content=json.dumps(dict(
                disposition="handled", reply="Passed", reflect="job")))
        call = dict(name="shell", arguments=json.dumps(dict(command=attempts[index])))
        return dict(role="assistant", tool_calls=[
            dict(id="attempt" + str(index), type="function", function=call)])

    with provider(state, chat=chat) as (config, _):
        config.update(Brain__HostAccount=pwd.getpwuid(os.getuid()).pw_name,
                      Brain__HostDirectory=str(state))
        if oversized:
            config['ORUX_REQUEST_BYTES'] = '32768'
        with host(state, True, configuration=config) as api:
            api("brain/setup", template="sequential", identity="Atlas", instructions="Coordinate.", model="check", profile="host")
            private = send(api, "private", "private", "unrelated discussion")
            result = send(api, "attempts", "job", "Test location")
            assert result["reply"] == "Passed"
            assert private["runId"] not in json.dumps(reflections)
            if oversized:
                evidence = reflections[0]["observations"]
                assert evidence["items"], evidence
                run, = evidence["items"]
                receipts = api("execution/tools", executionId=result["runId"])["items"]
                assert [c["id"] for c in run["tools"]] == [c["id"] for c in receipts]
                assert run["more"] and "repaired" in run["tools"][-1]["excerpt"]
                from personal_learning import apply
                observation = dict(eventId="attempts", callId=receipts[0]["id"], artifact=True)
                page = apply(api, "inspectfirst", "investigate", observation)
                assert page["truncated"] and "☃" in page["excerpt"], page
                next_page = apply(api, "inspectnext", "investigate",
                                  dict(observation, offset=page["nextOffset"]))
                assert next_page["offset"] == page["nextOffset"] and "☃" in next_page["excerpt"]
                api("execution/expire-evidence", executionId=result["runId"])
                expired = apply(api, "expired", "investigate", observation)
                assert expired["availability"] == "expired" and not expired["excerpt"]
                return
            run, = reflections[0]["observations"]["items"]
            assert run["runId"] == result["runId"]
            calls = run["tools"]
            assert [c["exitCode"] for c in calls] == [1, 2, 0], calls
            assert "wrong-region" in calls[1]["excerpt"], calls
            assert "corrected-region-north" in calls[2]["artifact"]["excerpt"]
            assert calls[2]["artifact"]["truncated"]
            receipts = api("execution/tools", executionId=result["runId"])["items"]
            assert [c["id"] for c in receipts] == [c["id"] for c in calls]
            api("execution/expire-evidence", executionId=result["runId"])
            send(api, "after", "job", "Review prior attempts")
            prior = reflections[-1]["observations"]["items"][-1]
            assert prior["runId"] == result["runId"]
            assert [c["exitCode"] for c in prior["tools"]] == [1, 2, 0]
            assert all(c["availability"] == "expired" and not c["excerpt"] and not c["artifact"]
                       for c in prior["tools"])


if __name__ == "__main__":
    import os
    import sys
    if sys.platform == "linux" and os.getuid() != 0:
        with tempfile.TemporaryDirectory() as folder:
            operational_evidence(Path(folder))
        with tempfile.TemporaryDirectory() as folder:
            operational_evidence(Path(folder), True)
