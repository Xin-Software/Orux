"""Bound attention independently of transcripts through the brain API."""

import tempfile
from pathlib import Path

from brain import wait
from operator_memory import rejected
from workflow_invocation import host


def exercise(api):
    api("brain/setup", identity="Atlas", instructions="Review", model="default")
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
    api("brain/setup", identity="Atlas", instructions="Review", model="default")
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
    api("brain/setup", identity="Atlas", instructions="Review", model="default")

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


def deferred_history(state):
    import json
    import time
    from datetime import datetime, timedelta, timezone
    from brain import provider

    deferred = False

    def respond(stimulus):
        nonlocal deferred
        if stimulus.get("stage") == "attention":
            return "{}"
        if stimulus["eventId"] == "early" and not deferred:
            deferred = True
            wake = datetime.now(timezone.utc) + timedelta(seconds=2)
            return json.dumps(dict(disposition="deferred", reason="waiting", wake=wake.isoformat()))
        return stimulus["message"]

    with provider(state, respond=respond) as (configuration, requests):
        with host(state, True, configuration=configuration) as api:
            api("brain/setup", identity="Atlas", instructions="Review", model="check",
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
            context, = api("brain/contexts")
            assert [a["eventId"] for a in context["accesses"]] == ["probe", "early", "later"]


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        deferred_history(Path(folder))


def checkpoint(state):
    with host(state, True) as api:
        api("brain/setup", identity="Atlas", instructions="Review", model="default")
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
