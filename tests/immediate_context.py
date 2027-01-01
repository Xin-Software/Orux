"""Exercise the installed context policy and recovery with a deterministic local provider."""
from contextlib import contextmanager
import json
from pathlib import Path
import tempfile

from brain import provider
from callable_brain import call
from cognition import send
from workflow_invocation import host


def exercise(state):
    views, pages = [], []

    def chat(request):
        last = request["messages"][-1]
        if last["role"] == "tool":
            pages.append(json.loads(json.loads(last["content"])["value"]))
        else:
            view = json.loads(last["content"])
            views.append(view)
            if view.get("eventId") == "read":
                key = view["experience"]["compacted"]["memories"][-1]
                return call("read_memory", ids=[key], sourceOffset=0)
        return dict(role="assistant", content="OK")

    @contextmanager
    def start(window):
        with provider(state, chat=chat, window=window, live_subjects=True) as (config, _):
            config.update(ORUX_MEMORY_GRAPH="1", ORUX_GRAPH_CONTEXT="1")
            with host(state, True, configuration=config) as api:
                yield api

    with start(32768) as api:
        api("brain/setup", identity="Atlas", instructions="Review work.", model="check")
        for i in range(24):
            text = f"Ticket {i} " + "record the previous release value " * 10
            assert send(api, f"seed-{i}", "work", text)["reply"] == "OK"
    with start(32768) as api:
        assert send(api, "resume", "work", "Continue")["reply"] == "OK"
        recent = views[-1]["experience"]["recent"]
        assert len(recent) == 24 and recent[0]["memoryId"] == "m1"
        assert all(t["reply"] == "OK" and "tools" in t for t in recent)
        assert len(views) == 25
    with start(4096) as api:
        assert send(api, "read", "work", "Check previous work")["reply"] == "OK"
        context = views[-1]["experience"]
        summary = context["compacted"]
        assert summary["count"] + len(context.get("recent", [])) == 25
        assert summary["pressure"] and summary["last"]["id"] == pages[0]["id"]
        assert "Ticket" in pages[0]["source"]
    with start(32768) as api:
        assert send(api, "reset", "other", "New task")["reply"] == "OK"
        assert not views[-1]["experience"]["recent"]


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        exercise(Path(folder))
    print("Immediate context, pressure, read-back and restart checks passed")
