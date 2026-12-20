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
