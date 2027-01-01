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
    prompts, searches, direct_reads = [], [], []

    def history():
        messages = [m for m in prompts[-1]["messages"] if m["role"] != "system"]
        assert messages[-1]["role"] == "user"
        assert json.loads(messages[-1]["content"]) == views[-1]
        pairs = list(zip(messages[:-1:2], messages[1:-1:2], strict=True))
        if pairs:
            assert "recent" not in views[-1]["experience"]
        else:
            assert not views[-1]["experience"].get("recent")
        assert all(u["role"] == "user" and a["role"] == "assistant" for u, a in pairs)
        return [(u["content"], a["content"]) for u, a in pairs]

    def chat(request):
        last = request["messages"][-1]
        if last["role"] == "tool":
            event = views[-1]["eventId"]
            if event in ("resume", "reset", "read"):
                result = json.loads(json.loads(last["content"])["value"])
                if event == "reset":
                    searches.extend(result["cards"])
                elif event == "resume":
                    direct_reads.append(result)
                else:
                    pages.append(result)
        else:
            view = json.loads(last["content"])
            views.append(view)
            prompts.append(request)
            if view["eventId"] == "resume":
                label = history()[-1][0].splitlines()[0]
                key = label.removeprefix("[memory: ").removesuffix("]")
                return call("read_memory", ids=[key], sourceOffset=0)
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
            if i == 1:
                assert history() == [("[memory: m1]\n" + views[0]["message"], "OK")]
            assert "memoryIndex" not in views[-1]["experience"]
            assert not set(views[-1]).intersection({
                "previous", "attention", "attentionSignals", "discoveries", "subjectHint",
                "similarRequests", "predictions", "opportunities", "reminders", "semanticComplete",
            })
        tools = {tool["function"]["name"] for tool in prompts[0]["tools"]}
        assert tools == {"read_memory", "search_memory", "memory_tree", "progress", "task"}, tools
        instructions = str(prompts[0]["messages"][:-1])
        assert "similarRequests" not in instructions and "Predict" not in instructions
    with start(32768) as api:
        assert send(api, "resume", "work", "Continue")["reply"] == "OK"
        assert history() == [(f"[memory: m{i+1}]\n" + views[i]["message"], "OK")
                             for i in range(24)]
        page, = direct_reads
        assert page["id"] == "m24" and page["source"].startswith(views[23]["message"])
        assert views[2]["experience"]["transition"] == dict(reason="completed", eventId="seed-2")
        assert len(views) == 25
        assert "Use read_memory directly" in instructions
    with start(32768, ORUX_REQUEST_BYTES="24576") as api:
        assert send(api, "size", "work", "Check retained work")["reply"] == "OK"
        context = views[-1]["experience"]
        summary = context["compacted"]
        assert summary["count"] > 8 and len(summary["memories"]) == 8
        assert summary["count"] + len(history()) == 25, summary
        assert history()[-1] == ("[memory: m25]\nContinue", "OK")
    with start(4096) as api:
        assert send(api, "read", "work", "Check previous work")["reply"] == "OK"
        context = views[-1]["experience"]
        summary = context["compacted"]
        assert summary["count"] + len(history()) == 26
        assert summary["pressure"] and summary["last"]["id"] == pages[0]["id"]
        assert "Ticket" in pages[0]["source"]
    with start(32768) as api:
        assert send(api, "reset", "other", "Find a previous Ticket")["reply"] == "OK"
        assert not history()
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
        messages = [text for text, _ in history()]
        assert all("Interrupted work" not in text for text in messages)
        assert messages[-1].endswith("Check previous work")
        assert sum(v.get("eventId") == "interrupt" for v in views) == 1


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        setup_checks(Path(folder))
    with tempfile.TemporaryDirectory() as folder:
        exercise(Path(folder))
    print("Immediate context, pressure, read-back and restart checks passed")
