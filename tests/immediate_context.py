"""Exercise the installed context policy and recovery with a deterministic local provider."""
from contextlib import contextmanager
import json
from pathlib import Path
import tempfile

from threading import Event

from brain import provider, wait
from callable_brain import call
from cognition import send
from workflow_invocation import host


def exercise(state):
    views, pages = [], []
    entered, release = Event(), Event()

    def chat(request):
        last = request["messages"][-1]
        if last["role"] == "tool":
            pages.append(json.loads(json.loads(last["content"])["value"]))
        else:
            view = json.loads(last["content"])
            views.append(view)
            if view.get("eventId") == "interrupt":
                entered.set()
                release.wait(15)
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
        setup = api("brain/setup", identity="Atlas", instructions="Review work.", model="check")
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

    request = dict(eventId="interrupt", conversationId="work", text="Interrupted work")
    try:
        # The host fixture kills the process on exit while the provider still holds its reply.
        with start(4096) as api:
            api("brain/send", **request)
            assert entered.wait(10)
            assert views[-1]["experience"]["compacted"]["pressure"]
    finally:
        release.set()
    with start(32768) as api:
        receipt = wait(api, "work", "interrupt", "uncertain")
        assert api("brain/send", **request)["runId"] == receipt["runId"]
        if not api("brain/status")["enabled"]:
            api("brain/activate", workflow="orux-brain", version=setup["version"])
        assert send(api, "continue", "work", "Resume safely")["reply"] == "OK"
        events = [t["eventId"] for t in views[-1]["experience"]["recent"]]
        assert "interrupt" not in events and events[-1] == "read"
        assert sum(v.get("eventId") == "interrupt" for v in views) == 1


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        exercise(Path(folder))
    print("Immediate context, pressure, read-back and restart checks passed")
