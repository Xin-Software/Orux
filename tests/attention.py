"""Bound attention independently of transcripts through the brain API."""

import tempfile
from pathlib import Path

from brain import wait
from operator_memory import rejected
from workflow_invocation import host


def exercise(api):
    api("brain/setup", template="sequential", identity="Atlas", instructions="Review", model="default")
    api("brain/limits", contexts=2, detailBytes=8192)
    def send(thread, event):
        api("brain/send", conversationId=thread, text=event, eventId=event)
        return wait(api, thread, event)["reply"]
    send("a", "first")
    send("b", "second")
    answer = send("a", "third")
    assert "first" in answer and "second" not in answer, answer
    contexts = {c["id"]: c for c in api("brain/contexts")}
    assert len(contexts) == 2 and all(c["level"] == "detailed" for c in contexts.values())
    version = contexts["a"]["revision"]
    send("a", "fourth")
    rejected("context_changed", api, "brain/compact", contextId="a", expectedRevision=version)
    send("c", "fifth")
    contexts = {c["id"]: c for c in api("brain/contexts")}
    assert set(contexts) == {"a", "c"}, contexts
    assert api("brain/history", conversationId="b")[0]["text"] == "second"
    api("brain/compact", contextId="a", expectedRevision=contexts["a"]["revision"])
    cue = next(c["cue"] for c in api("brain/contexts") if c["id"] == "a")
    assert "first" in cue and "third" in cue, cue
    api("brain/focus", conversationId="other", contextId="a", objective="Review related work")
    reply = send("other", "sixth")
    assert "fourth" in reply and "fifth" not in reply, reply
    assert "sixth" not in str(api("brain/history", conversationId="a"))
    assert sum(c["detailBytes"] for c in api("brain/contexts")) <= 8192


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder, host(Path(folder), True) as api:
        exercise(api)


def personal(api):
    api("brain/setup", template="sequential", identity="Atlas", instructions="Review", model="default")
    api("brain/send", conversationId="source", eventId="source", text="source")
    source = wait(api, "source", "source")
    schema = dict(type="object", properties={"body": dict(type="string")}, required=["body"])
    api("document/define", name="note", version=1, schema=schema)
    for keep, marker in [(True, "approved"), (False, "unrelated")]:
        saved = api("document/save", name="note", version=1, runId=source["runId"],
            expectedRevision=0, personal=keep, payload=dict(body="inspection " + marker))
        if keep:
            document_id = saved["id"]
    api("brain/send", conversationId="other", eventId="query", text="inspection")
    reply = wait(api, "other", "query")
    assert "approved" in reply["reply"] and "unrelated" not in reply["reply"], reply
    assert reply["sources"] == [dict(runId=source["runId"], revision=1, documentId=document_id)]


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder, host(Path(folder), True) as api:
        personal(api)


def switch_during_request(api, started, resume):
    api("brain/focus", conversationId="thread", contextId="original", objective="Initial")
    api("brain/send", conversationId="thread", eventId="hold", text="hold admission")
    assert started.wait(10)
    api("brain/focus", conversationId="thread", contextId="later", objective="Changed")
    resume.set()
    wait(api, "thread", "hold")
    assert [item["id"] for item in api("brain/contexts")] == ["original"]
    api("brain/send", conversationId="thread", eventId="next", text="next")
    wait(api, "thread", "next")
    assert [item["id"] for item in api("brain/contexts")] == ["later", "original"]


if __name__ == "__main__":
    from brain import provider_checks

    with tempfile.TemporaryDirectory() as folder:
        provider_checks(Path(folder), switch_during_request)


def retirement(api):
    api("brain/setup", template="sequential", identity="Atlas", instructions="Review", model="default")

    def send(event):
        api("brain/send", conversationId="topic", eventId=event, text=event)
        return wait(api, "topic", event)["reply"]

    send("obsolete")
    for _ in range(3):
        context, = api("brain/contexts")
        api("brain/compact", contextId="topic", expectedRevision=context["revision"])
    assert not api("brain/contexts")
    reply = send("fresh")
    assert "obsolete" not in reply, reply
    context, = api("brain/contexts")
    assert context["objective"] == "fresh" and context["visits"] == 1
    send("continue")
    context, = api("brain/contexts")
    updated, = api("brain/compact", contextId="topic", expectedRevision=context["revision"])
    assert "obsolete" not in updated["cue"] and "fresh" in updated["cue"]
    assert api("brain/history", conversationId="topic")[0]["text"] == "obsolete"
    active = api("brain/context-history", contextId="topic")["turns"]
    assert [row["eventId"] for row in active] == ["fresh", "continue"]
    archive = api("brain/context-history", contextId="topic", archive=True)["turns"]
    assert archive[0]["message"] == "obsolete" and archive[0]["archived"]
    assert archive[1:] == active


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder, host(Path(folder), True) as api:
        retirement(api)


def deferred_history(state, split=False):
    import json
    import time
    from datetime import datetime, timedelta, timezone
    from brain import provider

    deferred = False

    def respond(stimulus):
        nonlocal deferred
        if stimulus.get("stage") == "attention":
            if split:
                return json.dumps(dict(contextId="resumed"))
            return "{}"
        if stimulus["eventId"] == "early" and not deferred:
            deferred = True
            wake = datetime.now(timezone.utc) + timedelta(seconds=2)
            return json.dumps(dict(disposition="deferred", reason="waiting", wake=wake.isoformat()))
        return stimulus["message"]

    with provider(state, respond=respond) as (configuration, requests):
        with host(state, True, configuration=configuration) as api:
            api("brain/setup", template="sequential", identity="Atlas", instructions="Review", model="check",
                historyLimit=1)
            def send(event):
                api("brain/send", conversationId="topic", eventId=event, text=event)
            send("early")
            wait(api, "topic", "early", "deferred")
            send("later")
            wait(api, "topic", "later")
            for _ in range(100):
                if api("brain/history", conversationId="topic")[0]["state"] == "handled":
                    break
                time.sleep(.05)
            send("probe")
            wait(api, "topic", "probe")
            history = json.loads(requests[-1][-1]["content"])["history"]
            assert [turn["EventId"] for turn in history["turns"]] == ["early"], history
            if split:
                attention = json.loads(requests[-2][-1]["content"])
                assert attention["previous"] == "resumed"
                return
            context, = api("brain/contexts")
            assert [a["eventId"] for a in context["accesses"]] == ["probe", "early", "later"]


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        deferred_history(Path(folder))
    with tempfile.TemporaryDirectory() as folder:
        deferred_history(Path(folder), split=True)


def checkpoint(state):
    with host(state, True) as api:
        api("brain/setup", template="sequential", identity="Atlas", instructions="Review", model="default")
        text = "x" * 200 + " key correction " + "y" * 200
        api("brain/send", conversationId="topic", eventId="fact", text=text)
        wait(api, "topic", "fact")
        context, = api("brain/contexts")
        context, = api("brain/compact", contextId="topic", expectedRevision=context["revision"])
        assert "key correction" not in context["cue"]
        history = api("brain/context-history", contextId="topic")
        turn, = history["turns"]
        assert not turn["evaluated"] and "key correction" in turn["message"]
        change = dict(contextId="topic", expectedRevision=context["revision"],
                      summary="retain key correction", level="condensed", events=["fact"])
        rejected("invalid_checkpoint", api, "brain/replace", **dict(change, events=["fake"]))
        api("brain/replace", **change)
    with host(state, True) as api:
        context, = api("brain/contexts")
        assert context["pending"] == 0 and context["cue"] == "retain key correction"
        rejected("context_changed", api, "brain/replace", **change)
        change["expectedRevision"] = context["revision"]
        rejected("invalid_checkpoint", api, "brain/replace", **change)
        api("brain/send", conversationId="topic", eventId="probe", text="continue")
        assert "retain key correction" in wait(api, "topic", "probe")["reply"]
        turns = api("brain/context-history", contextId="topic")["turns"]
        assert [turn["evaluated"] for turn in turns] == [True, False]
        current, = api("brain/contexts")
        reduced, = api("brain/compact", contextId="topic", expectedRevision=current["revision"])
        assert "retain key correction" in reduced["cue"]
        assert reduced["pending"] == 1


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        checkpoint(Path(folder))


def previous_subject(state, previous=None):
    import json
    from threading import Event
    from brain import provider
    from cognition import send

    catalogues, decisions = {}, {}
    started, resume = Event(), Event()

    def respond(turn):
        event = turn["eventId"]
        if turn.get("stage") == "attention":
            catalogues[event] = turn
            return json.dumps(dict(contextId="garden" if event in ("seeds", "water") else "release"))
        decisions[event] = turn["history"]
        return "hold admission" if event == "explicit" else "Understood"

    with provider(state, (started, resume), respond=respond) as (config, _):
        with host(state, True, configuration=config, binary=previous) as api:
            api("brain/setup", template="sequential", identity="Atlas", instructions="Coordinate.", model="check")
            send(api, "seed-context", "other", "Initial task")
            send(api, "deploy", "A", "Deploy Project Flare at 21:00 UTC")
            send(api, "seeds", "A", "Plant tomato seeds")
        with host(state, True, configuration=config) as api:
            send(api, "water", "A", "How often should I water them?")
            assert catalogues["water"].get("previous") == "garden", catalogues["water"]
            send(api, "resume", "B", "When will Flare deploy?")
            assert not catalogues["resume"].get("previous")
            turn, = decisions["resume"]["turns"]
            assert "21:00 UTC" in turn["Message"]
            send(api, "confirm", "B", "Are you sure?")
            assert catalogues["confirm"]["previous"] == "release"
            api("brain/focus", conversationId="B", contextId="B", objective="Explicit")
            api("brain/send", eventId="explicit", conversationId="B", text="Use route")
            try:
                assert started.wait(10)
                api("brain/focus", conversationId="C", contextId="garden", objective="Seeds")
                api("brain/send", eventId="queued", conversationId="C", text="Check Flare")
                for _ in range(3):
                    garden = next(c for c in api("brain/contexts") if c["id"] == "garden")
                    api("brain/compact", contextId="garden", expectedRevision=garden["revision"])
            finally:
                resume.set()
            wait(api, "B", "explicit")
            assert "explicit" not in catalogues and decisions["explicit"]["id"] == "B"
            wait(api, "C", "queued")
            assert "queued" in catalogues and decisions["queued"]["id"] == "release"
            send(api, "switch", "A", "Back to Flare")
            assert catalogues["switch"]["previous"] == "release"


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        previous_subject(Path(folder))


def deferred_retirement(state):
    import json
    import time
    from brain import provider
    from cognition import send
    from commitments import delivered

    decisions = {}

    def respond(turn):
        if turn.get("stage") == "attention":
            return json.dumps(dict(contextId="garden", retain=turn["eventId"] != "skip"))
        if turn.get("stage") == "reflection":
            return "Malformed reflection"
        decisions[turn["eventId"]] = turn
        if turn["eventId"] == "water":
            return json.dumps(dict(disposition="handled", reply="Water daily", reflect="garden",
                obligations=[dict(id="report", kind="intention", objective="Check garden",
                                  criteria="Ready", eventId="result")]))
        return "Started"

    with provider(state, respond=respond) as (config, requests):
        with host(state, True, configuration=config) as api:
            api("brain/setup", template="sequential", identity="Atlas", instructions="Test.", model="check")
            api("brain/limits", contexts=2, detailBytes=4096)
            send(api, "seeds", "garden", "Plant tomatoes")
            api("brain/send", eventId="water", conversationId="A", text="Water?" + "." * 4100)
            held = wait(api, "A", "water", "deferred")
            assert held["reason"] == "attention_capacity"
            api("brain/replace", contextId="garden", expectedRevision=1, level="retired",
                events=["seeds"], summary="Done")
        count = len(requests)
        with host(state, True, configuration=config) as api:
            api("brain/limits", contexts=2, detailBytes=8192)
            for _ in range(100):
                item, = api("brain/history", conversationId="A")
                if item["state"] == "handled":
                    break
                time.sleep(.05)
            assert item["reply"] == "Water daily" and item["runId"] == held["runId"]
            assert len(requests) == count
            assert not api("brain/contexts")
            history = api("brain/context-history", contextId="garden", archive=True)["turns"]
            assert [row["eventId"] for row in history] == ["seeds", "water"], history
            assert all(row["archived"] for row in history)
            send(api, "fresh", "garden", "Fresh start")
            assert decisions["fresh"]["history"]["turns"] == []
            send(api, "skip", "garden", "Do not retain")
            send(api, "result", "garden", "Checked")
            assert [t["EventId"] for t in decisions["result"]["history"]["turns"]] == ["fresh"]
            delivered(api, "report")
            review = decisions[" review report"]
            assert review["origin"]["archived"] and review["origin"]["contextId"] == "garden"
            assert review["origin"]["objective"] == "Plant tomatoes"
            assert review["origin"]["eventId"] == "water" and not review["history"]


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        deferred_retirement(Path(folder))


def subject_pages(state):
    """Find a compacted subject outside orientation and resume it after restart."""
    import json
    from brain import provider
    from callable_brain import call
    from cognition import send

    def chat(request):
        messages = request["messages"]
        if messages[-1]["role"] == "tool":
            result = json.loads(json.loads(messages[-1]["content"])["value"])
            if "contexts" in result:
                assert len(result["contexts"]) == 1, result
                return call("attend", contextId=result["contexts"][0]["id"])
            if result["id"] == "s0" and result["cue"]:
                return dict(role="assistant", content=result["cue"])
            return dict(role="assistant", content="OK")
        turn = json.loads(messages[-1]["content"])
        if turn["eventId"] == "resume":
            assert "Flare" not in str(turn["attention"])
            search = call("attend", search="Flare")
            search["tool_calls"][0]["id"] = "call_search"
            return search
        return call("attend", contextId=turn["eventId"], objective=turn["message"])

    with provider(state, chat=chat) as (config, requests):
        with host(state, True, configuration=config) as api:
            api("brain/setup", identity="Atlas", instructions="Test.", model="check", historyLimit=40)
            send(api, "s0", "original", "Flare")
            api("brain/replace", contextId="s0", expectedRevision=1, level="condensed",
                events=["s0"], summary="Deploy at 21 UTC")
            for i in range(1, 34):
                send(api, f"s{i}", "other", f"Task {i}")
        with host(state, True, configuration=config) as api:
            first = api("brain/contexts", limit=20)
            rest = api("brain/contexts", offset=len(first), limit=20)
            assert len(first) == 20 and len(rest) == 14
            assert len({c["id"] for c in first + rest}) == 34
            assert send(api, "resume", "fresh", "When?")["reply"] == "Deploy at 21 UTC"
            turns = api("brain/context-history", contextId="s0")["turns"]
            assert [t["eventId"] for t in turns] == ["s0", "resume"]
            api("brain/limits", contexts=0, detailBytes=65536)


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        subject_pages(Path(folder))
