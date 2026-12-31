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

    def chat(request):
        messages = request["messages"]
        view = json.loads(next(m["content"] for m in messages if m["role"] == "user"))
        if view["stage"] == "discovery":
            if messages[-1]["role"] == "tool":
                print(messages[-1]["content"][:250])
                return dict(role="assistant", content="Done")
            rows = view["window"]
            windows.append([row["eventId"] for row in rows])
            return call("remember", finding="Aurora uses 579.", scope="Aurora",
                        sources=[rows[0]["eventId"]], uncertainty="Current setting")
        event = view["eventId"]
        views[event] = view
        if event == "skip" and messages[-1]["role"] != "tool":
            return call("attend", contextId="omit", objective="Test", retain=False)
        return dict(role="assistant", content="OK")

    def send(event, thread="one"):
        api("brain/send", eventId=event, conversationId=thread, text="Aurora uses 579.")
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


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        exercise(Path(folder))
