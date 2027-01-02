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
    # Keep settlement independent of the user's literal JSON.
    def reply(turn):
        return json.dumps(dict(disposition="handled", reply=turn["message"]))

    with provider(state, respond=reply) as (config, requests), host(state, True, configuration=config) as api:
        settings = dict(identity="Atlas", instructions="Review work.", model="check")
        rejected("invalid_template", api, "brain/setup", template="sequential", **settings)
        assert not api("brain/status")["configured"]
        api("brain/setup", historyLimit=0, **settings)
        literal = '{"version":1,"stage":"operator","source":"operator","message":"nested"}'
        for event, text in (("first", literal), ("second", "second")):
            assert send(api, event, "work", text)["reply"] == text
        assert requests[0][-1]["content"] == literal
        assert len(requests) == 2
        assert [m["content"] for m in requests[-1] if m["role"] == "user"] == ["second"]


def correction_checks(state):
    text = "Check this again in 2099."
    proposal = dict(disposition="deferred", reason="Wait for the review")
    def chat(request):
        if request.get("tools"):
            return dict(role="assistant", content=json.dumps(proposal))
        return dict(role="assistant", content=json.dumps(dict(proposal, wake="2099-01-01T00:00:00Z")))

    with provider(state, chat=chat) as (config, requests), host(state, True, configuration=config) as api:
        api("brain/setup", identity="Atlas", instructions="Review work.", model="check")
        api("brain/send", eventId="wait", conversationId="work", text=text)
        wait(api, "work", "wait", "deferred")
        initial, repair = requests
        system = " ".join(m["content"] for m in initial if m["role"] == "system")
        assert system.count("Review work.") == 1
        assert "resumption" not in system and "budgetProgress" not in system
        assert "search_memory" not in system and "read_memory" not in system
        evidence = json.loads(repair[-1]["content"])
        assert evidence["request"] == text and evidence["reason"] == "invalid_brain_deadline"
        assert json.loads(evidence["proposal"]) == proposal


def paged_reads(state):
    text = "Juniper " + 'big "tree" 🌳\n' * 224 + "end"
    pages = []

    def chat(request):
        last = request["messages"][-1]
        if last["role"] == "user" and last["content"] == "Find the tree":
            return call("search_memory", query="Juniper")
        if last["role"] == "tool":
            result = json.loads(json.loads(last["content"])["value"])
            if "cards" in result:
                assert result["cards"][0]["id"] == "m1"
                return call("read_memory", ids=["m1"])
            document, = result["documents"]
            pages.append(document["content"])
            if document["nextCursor"] is not None:
                action = call("read_memory", ids=["m1"], cursor=document["nextCursor"])
                action["tool_calls"][0]["id"] += str(len(pages))
                return action
        return dict(role="assistant", content="OK")

    with provider(state, chat=chat, window=32768) as (config, _):
        config.update(ORUX_TOOL_BYTES="3072")
        with host(state, True, configuration=config) as api:
            api("brain/setup", identity="Atlas", instructions="Review work.", model="check")
            assert send(api, "seed", "source", text)["reply"] == "OK"
            assert send(api, "read", "other", "Find the tree")["reply"] == "OK"
    assert len(pages) > 1 and "".join(pages) == text + "\nOK\n[]"


def exercise(state):
    views, pages = [], []
    entered, release = Event(), Event()
    prompts, searches, direct_reads = [], [], []

    def history():
        messages = [m for m in prompts[-1]["messages"] if m["role"] != "system"]
        assert messages[-1]["role"] == "user"
        assert messages[-1]["content"] == views[-1]
        pairs = list(zip(messages[:-1:2], messages[1:-1:2], strict=True))
        assert all(u["role"] == "user" and a["role"] == "assistant" for u, a in pairs)
        return [(u["content"], a["content"]) for u, a in pairs]

    def references():
        refs = [m["content"] for m in prompts[-1]["messages"] if m["role"] == "system"
                and m["content"].startswith("Earlier memories: ")]
        if not refs:
            return []
        line, = refs
        keys = line.removeprefix("Earlier memories: ").split()
        assert 1 <= len(keys) <= 8 and all(k[0] == "m" and k[1:].isdigit() for k in keys)
        return keys

    def chat(request):
        last = request["messages"][-1]
        if last["role"] == "tool":
            event = views[-1]
            if event in ("Continue", "Find a previous Ticket", "Check previous work"):
                result = json.loads(json.loads(last["content"])["value"])
                if event == "Find a previous Ticket":
                    searches.extend(result["cards"])
                elif event == "Continue":
                    direct_reads.extend(result["documents"])
                else:
                    pages.extend(result["documents"])
        else:
            view = last["content"]
            views.append(view)
            prompts.append(request)
            if view == "Continue":
                return call("read_memory", ids=["m24"])
            if view == "Find a previous Ticket":
                return call("search_memory", query="Ticket")
            if view.startswith("Ticket 0 "):
                return call("task", id="review", objective="Review release", state="open")
            if view.startswith("Ticket 1 "):
                return call("task", id="review", state="completed")
            if view == "Interrupted work":
                entered.set()
                release.wait(15)
            if view == "Check previous work":
                key = references()[-1]
                return call("read_memory", ids=[key])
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
            assert views[-1] == text and not references()
            assert history() == [(prior, "OK") for prior in views[:-1]]
            if i:
                previous = prompts[-2]["messages"]
                assert prompts[-1]["messages"][:len(previous)] == previous
        tools = {tool["function"]["name"] for tool in prompts[0]["tools"]}
        assert tools == {"read_memory", "search_memory", "memory_tree", "progress", "task"}, tools
        instructions = str(prompts[0]["messages"][:-1])
        assert "similarRequests" not in instructions and "Predict" not in instructions
    with start(32768) as api:
        assert send(api, "resume", "work", "Continue")["reply"] == "OK"
        assert history() == [(prior, "OK") for prior in views[:24]]
        page, = direct_reads
        assert page["id"] == "m24" and page["content"].startswith(views[23])
        assert not references()
        assert len(views) == 25
        descriptions = {tool["function"]["name"]: tool["function"]["description"]
                        for tool in prompts[0]["tools"]}
        assert "Use read_memory directly" in descriptions["read_memory"]
        assert "Orchid AND (budget OR cost)" in descriptions["search_memory"]
        assert "Follow references" in instructions
        assert "Earlier memories" in descriptions["read_memory"]
    with start(32768, ORUX_REQUEST_BYTES="24576") as api:
        assert send(api, "size", "work", "Check retained work")["reply"] == "OK"
        displaced = 25 - len(history())
        assert displaced > 8
        assert references() == [f"m{i}" for i in range(displaced-7, displaced+1)]
        assert history()[-1] == ("Continue", "OK")
    with start(4096) as api:
        assert send(api, "read", "work", "Check previous work")["reply"] == "OK"
        displaced = 26 - len(history())
        assert references()[-1] == pages[0]["id"] == f"m{displaced}"
        assert "Ticket" in pages[0]["content"]
    with start(32768) as api:
        assert send(api, "reset", "other", "Find a previous Ticket")["reply"] == "OK"
        assert not history()
        assert not references()
        assert searches and searches[0]["id"].startswith("m")

    request = dict(eventId="interrupt", conversationId="work", text="Interrupted work")
    try:
        # The host fixture kills the process on exit while the provider still holds its reply.
        with start(4096) as api:
            api("brain/send", **request)
            assert entered.wait(10)
            assert references()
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
        assert views.count("Interrupted work") == 1


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        setup_checks(Path(folder))
    with tempfile.TemporaryDirectory() as folder:
        correction_checks(Path(folder))
    with tempfile.TemporaryDirectory() as folder:
        paged_reads(Path(folder))
    with tempfile.TemporaryDirectory() as folder:
        exercise(Path(folder))
    print("Immediate context, pressure, read-back and restart checks passed")
