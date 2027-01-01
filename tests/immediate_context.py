"""Exercise the installed context policy and recovery with a deterministic local provider."""
from contextlib import contextmanager
import json
from pathlib import Path
import tempfile

from threading import Event

from brain import call, provider, send, wait
from operator_memory import rejected
from workflow_invocation import host


def setup_checks(state):
    with provider(state) as (config, requests), host(state, True, configuration=config) as api:
        settings = dict(identity="Atlas", instructions="Review work.", model="check")
        rejected("invalid_template", api, "brain/setup", template="sequential", **settings)
        assert not api("brain/status")["configured"]
        api("brain/setup", historyLimit=0, **settings)
        for event in ("first", "second"):
            assert send(api, event, "work", event)["reply"] == event
        assert len(requests) == 2
        view = json.loads(requests[-1][-1]["content"])
        assert "experience" not in view and "recent" not in view
        assert "first" not in str(view)


def exercise(state):
    views, pages = [], []
    entered, release = Event(), Event()
    prompts, searches = [], []

    def chat(request):
        last = request["messages"][-1]
        if last["role"] == "tool":
            if views[-1]["eventId"] == "reset":
                searches.extend(json.loads(json.loads(last["content"])["value"])["cards"])
            if views[-1]["eventId"] == "read":
                pages.append(json.loads(json.loads(last["content"])["value"]))
        else:
            view = json.loads(last["content"])
            views.append(view)
            prompts.append(request)
            if view["eventId"] == "reset":
                return call("search_memory", query="Ticket")
            if view["eventId"] == "seed-0":
                return call("task", id="review", objective="Review release", state="open")
            if view["eventId"] == "seed-1":
                return call("task", id="review", state="completed")
            if view.get("eventId") == "interrupt":
                entered.set()
                release.wait(15)
            if view.get("eventId") == "read":
                key = view["experience"]["compacted"]["memories"][-1]
                return call("read_memory", ids=[key], sourceOffset=0)
        return dict(role="assistant", content="OK")

    @contextmanager
    def start(window, **limits):
        with provider(state, chat=chat, window=window) as (config, _):
            config.update(limits)
            with host(state, True, configuration=config) as api:
                yield api

    with start(32768) as api:
        setup = api("brain/setup", identity="Atlas", instructions="Review work.", model="check")
        for i in range(24):
            text = f"Ticket {i} " + "record the previous release value " * 58
            assert send(api, f"seed-{i}", "work", text)["reply"] == "OK"
            assert "memoryIndex" not in views[-1]["experience"]
            assert not set(views[-1]).intersection({
                "previous", "attention", "attentionSignals", "discoveries", "subjectHint",
                "similarRequests", "predictions", "opportunities", "reminders", "semanticComplete",
            })
        tools = {tool["function"]["name"] for tool in prompts[0]["tools"]}
        assert tools == {"read_memory", "search_memory", "remember", "progress", "task"}, tools
        instructions = str(prompts[0]["messages"][:-1])
        assert "similarRequests" not in instructions and "Predict" not in instructions
    with start(32768) as api:
        assert send(api, "resume", "work", "Continue")["reply"] == "OK"
        recent = views[-1]["experience"]["recent"]
        assert [t["eventId"] for t in recent] == [f"seed-{i}" for i in range(24)]
        assert recent[0]["memoryId"] == "m1"
        assert views[2]["experience"]["transition"] == dict(reason="completed", eventId="seed-2")
        assert recent[1]["message"].startswith("Ticket 1 ")
        assert all(t["reply"] == "OK" and "tools" in t for t in recent)
        assert len(views) == 25
    with start(32768, ORUX_REQUEST_BYTES="24576") as api:
        assert send(api, "size", "work", "Check retained work")["reply"] == "OK"
        context = views[-1]["experience"]
        summary = context["compacted"]
        assert summary["count"] > 8 and len(summary["memories"]) == 8
        assert summary["count"] + len(context["recent"]) == 25, summary
        assert context["recent"][-1]["eventId"] == "resume"
    with start(4096) as api:
        assert send(api, "read", "work", "Check previous work")["reply"] == "OK"
        context = views[-1]["experience"]
        summary = context["compacted"]
        assert summary["count"] + len(context.get("recent", [])) == 26
        assert summary["pressure"] and summary["last"]["id"] == pages[0]["id"]
        assert "Ticket" in pages[0]["source"]
    with start(32768) as api:
        assert send(api, "reset", "other", "Find a previous Ticket")["reply"] == "OK"
        assert not views[-1]["experience"]["recent"]
        assert "memoryIndex" not in views[-1]["experience"]
        assert searches and searches[0]["id"].startswith("m")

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
        setup_checks(Path(folder))
    with tempfile.TemporaryDirectory() as folder:
        exercise(Path(folder))
    print("Immediate context, pressure, read-back and restart checks passed")
