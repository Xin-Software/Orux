"""Exercise durable intake, exclusion and source-backed learning with native Discovery."""
import json
from pathlib import Path
import tempfile

from brain import provider, wait
from callable_brain import call
from discovery import until
from workflow_invocation import host


def exercise(root):
    windows = []
    views = {}
    changes = []

    def chat(request):
        messages = request["messages"]
        view = json.loads(next(m["content"] for m in messages if m["role"] == "user"))
        if view["stage"] == "discovery":
            rows = view["window"]
            if messages[-1]["role"] != "tool":
                windows.append([row["eventId"] for row in rows])
                if changes:
                    assert view["knowledge"], view
                    return call("recall", query="Aurora")
                return call("encode", finding="Aurora uses 579.", scope="Aurora",
                            sources=[rows[0]["eventId"]], uncertainty="Current setting")
            if messages[-1]["tool_call_id"] == "call_recall":
                original = changes[0]["id"]
                assert original in messages[-1]["content"]
                revision = (dict(id=original, expectedRevision=1) if len(changes) == 1
                            else dict(links=[dict(id=original, kind="supersedes")]))
                return call("encode", finding=rows[-1]["message"], scope="Aurora",
                            sources=[rows[-1]["eventId"]], uncertainty="Revised", **revision)
            result = json.loads(messages[-1]["content"])
            assert result["outcome"] == "done", result
            changes.append(json.loads(result["value"]))
            return dict(role="assistant", content="Done")
        event = view["eventId"]
        views[event] = view
        if event == "skip" and messages[-1]["role"] != "tool":
            return call("attend", contextId="omit", objective="Test", retain=False)
        return dict(role="assistant", content="OK")

    def send(event, thread="one", text="Aurora uses 579."):
        api("brain/send", eventId=event, conversationId=thread, text=text)
        return wait(api, thread, event)

    with provider(root, chat=chat, window=32768) as (config, _):
        config.update(ORUX_EXPERIMENT_WINDOW_TURNS="2", ORUX_EXPERIMENT_EXPERIENCE_BYTES="16384",
                      ORUX_EXPERIMENT_MEMORY="knowledge")
        with host(root, True, configuration=config) as api:
            api("brain/setup", model="check", identity="Engineer", instructions="Help.")
            api("brain/discovery-install", intake="automatic")
            send("first")
            send("skip")
            assert not api("brain/discovery")["items"]
        with host(root, True, configuration=config) as api:
            send("second")
            send("second")
            assert len(api("brain/discovery")["items"]) == 1
            api("brain/discovery-control", action="resume")
            until(lambda: api("brain/discovery")["items"][0]["state"] == "done")
            assert windows == [["first", "second"]], windows
            docs = api("document/search", query="Aurora")["items"]
            assert docs and "first" in docs[0]["evidenceEvents"], docs
            send("fresh", "other")
            index = views["fresh"]["experience"]["memoryIndex"]
            assert index and index[0]["id"] == docs[0]["id"], index
            send("correct", text="Aurora now uses 681.")
            until(lambda: len(changes) == 2)
            assert changes[1]["revision"] == 2 and changes[1]["id"] == changes[0]["id"]
            send("third")
            send("replace", text="Aurora permanently replaced 681 with 754.")
            until(lambda: len(changes) == 3)
            assert changes[2]["links"][0]["kind"] == "supersedes", changes[2]
            assert windows == [["first", "second"], ["fresh", "correct"], ["third", "replace"]]
            send("verify", "final", "What setting does Aurora use?")
            cards = views["verify"]["experience"]["memoryIndex"]
            assert any(c.get("links") and "754" in c["description"] for c in cards), cards



if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        exercise(Path(folder))
