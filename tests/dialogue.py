"""Inspect real Orux Chat Completions requests without asking the model to Attend."""
import json
from pathlib import Path
import tempfile

from brain import provider, wait
from callable_brain import call
from workflow_invocation import host


def exercise(state, limit=2, baseline=False):
    turns = {}

    def chat(request):
        last = request["messages"][-1]
        if last["role"] == "tool":
            return dict(role="assistant", content="Excluded")
        turn = json.loads(last["content"])
        assert turn.get("subjectHint") == ("Synthetic subject" if turn.get("recent") else None)
        turns[turn["eventId"]] = turn.get("recent", [])
        if turn["message"] == "Exclude":
            return call("attend", contextId="private", objective="Private", retain=False)
        answer = dict(role="assistant", content="Reply " + turn["eventId"])
        if turn["eventId"] != "a":
            return answer
        details = dict(cached_tokens=3, cache_write_tokens=5,
                       cache_write_tokens_details=dict(ttl_30m_tokens=4, ttl_12h_tokens=1))
        return answer, dict(prompt_tokens=10, completion_tokens=2, total_tokens=12,
                            prompt_tokens_details=details)

    def send(event, message, thread="developer"):
        api("brain/send", conversationId=thread, eventId=event, text=message)
        return wait(api, thread, event)

    with provider(state, chat=chat) as (config, messages):
        with host(state, True, configuration=config) as api:
            api("brain/setup", identity="Developer", instructions="Help.", model="check",
                historyLimit=limit)
            run = send("a", "First A, second B.")["runId"]
            second = send("b", "What about the second option?")["runId"]
            print("Recent exchange delivered without Attend:", bool(turns["b"]), flush=True)
            if baseline:
                assert not turns["b"]
                return
            assert len(messages) == (3 if limit else 2) and not api("brain/contexts")
            assert turns["b"] == ([dict(eventId="a", message="First A, second B.",
                                         reply="Reply a")] if limit else [])
            send("x", "Private", "other")
            assert not turns["x"]
            send("excluded", "Exclude")
        with host(state, True, configuration=config) as api:
            send("c", "What did we discuss?")
            send("d", "Thanks")
            assert [t["eventId"] for t in turns["c"]] == (["a", "b"] if limit else [])
            assert [t["eventId"] for t in turns["d"]] == (["b", "c"] if limit else [])
            if limit:
                api("brain/focus", conversationId="developer", contextId="A", objective="Review")
                send("routed", "Review A")
                send("same", "Continue")
                api("brain/focus", conversationId="developer", contextId="B", objective="Test")
                send("different", "Review B")
                assert not turns["routed"] and not turns["different"]
                assert [t["eventId"] for t in turns["same"]] == ["routed"]
            attempts = api("execution/models", executionId=second)["items"]
            assert len(attempts) == (2 if limit else 1)
            missing = attempts[-1]
            assert missing.get("cacheWrites") is None and missing.get("ordinaryInputTokens") is None
            row, = api("execution/models", executionId=run)["items"]
            assert row["cachedTokens"] == 3 and row.get("ordinaryInputTokens") == 2, row
            assert row["cacheWrites"] == dict(total=5, short=4, extended=1), row


if __name__ == "__main__":
    for count in (2, 0):
        with tempfile.TemporaryDirectory() as folder:
            exercise(Path(folder), count)
