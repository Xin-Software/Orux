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
    api("brain/focus", conversationId="other", contextId="a", objective="Review related work")
    reply = send("other", "sixth")
    assert "fourth" in reply and "fifth" not in reply, reply
    assert "sixth" not in str(api("brain/history", conversationId="a"))
    assert sum(c["detailBytes"] for c in api("brain/contexts")) <= 8192


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder, host(Path(folder), True) as api:
        exercise(api)
