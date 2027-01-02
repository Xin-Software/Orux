"""Exercise the installed context policy and recovery with a deterministic local provider."""
from contextlib import closing, contextmanager
import sqlite3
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
        api("brain/setup", **settings)
        assert not {"historyLimit", "recallLimit"}.intersection(api("brain/status"))
        literal = '{"version":1,"stage":"operator","source":"operator","message":"nested"}'
        for event, text in (("first", literal), ("second", "second")):
            assert send(api, event, "work", text)["reply"] == text
        assert requests[0][-1]["content"] == literal
        assert len(requests) == 2
        assert [m["content"] for m in requests[-1] if m["role"] == "user"] == [literal, "second"]


def tool_history(state):
    def chat(request):
        last = request["messages"][-1]
        if last["role"] == "user" and last["content"] == "Search for Larch":
            return call("search_memory", query="Larch OR Larix")
        if last["role"] == "user" and last["content"] == "Open the first exchange":
            return call("read_memory", ids=["m1"])
        return dict(role="assistant", content="No matches")

    with provider(state, chat=chat) as (config, requests):
        with host(state, True, configuration=config) as api:
            api("brain/setup", identity="Atlas", instructions="Review work.", model="check")
            send(api, "first", "project", "Search for Larch")
        with host(state, True, configuration=config) as api:
            send(api, "next", "project", "What did you search for?")
            history = [m for m in requests[-1] if m["role"] != "system"]
            assert [m["role"] for m in history] == [
                "user", "assistant", "user"], history
            invocation, = requests[1][-2]["tool_calls"]
            assert invocation["function"]["name"] == "search_memory"
            assert json.loads(invocation["function"]["arguments"]) == {"query": "Larch OR Larix"}
            assert requests[1][-1]["tool_call_id"] == invocation["id"]
            assert history[1]["content"] == "No matches"
            send(api, "open", "project", "Open the first exchange")
            result = json.loads(json.loads(requests[-1][-1]["content"])["value"])
            assert "Larch OR Larix" in result["documents"][0]["content"]
            send(api, "other", "private", "Separate conversation")
            assert [m["role"] for m in requests[-1] if m["role"] != "system"] == ["user"]
    with closing(sqlite3.connect(state / "orux.db")) as db:
        searches = db.execute("SELECT count(*) FROM graph_access WHERE method='search_memory'")
        assert searches.fetchone() == (1,)
        assert not db.execute("SELECT 1 FROM graph_search WHERE graph_search MATCH 'Larix'").fetchall()


def batch_history(state, capture, pressure):
    def chat(request):
        last = request["messages"][-1]
        if last["role"] == "user" and last["content"] == "Search":
            batch = call("search_memory", query="Larch")
            other, = call("search_memory", query="Birch")["tool_calls"]
            other["id"] = "call_2"
            batch["tool_calls"].append(other)
            return batch
        if last.get("tool_call_id") == "call_2":
            follow = call("search_memory", query="Larch OR Birch")
            follow["tool_calls"][0]["id"] = "follow"
            return follow
        return dict(role="assistant", content="OK")

    with provider(state, chat=chat) as (config, requests):
        config["ORUX_CAPTURE_EVIDENCE"] = str(capture).lower()
        if pressure:
            prefer(config, 256)
        with host(state, True, configuration=config) as api:
            api("brain/setup", identity="Atlas", instructions="Review work.", model="check")
            send(api, "seed", "work", "Larch grows here")
            for event in (("a",) if pressure else ("a", "b")):
                send(api, event, "work", "Search")
            send(api, "last", "work", "Recap")
            history = requests[-1]
            assert not any(m.get("tool_calls") or m["role"] == "tool" for m in history)
            expected = ["Search", "OK", "Recap"]
            if not pressure:
                expected = ["Larch grows here", "OK", "Search", "OK"] + expected
            assert [m["content"] for m in history if m["role"] != "system"] == expected
            for i, number in ([(2, 2)] if pressure else [(2, 2), (5, 3)]):
                request = requests[i]
                calls = request[-3]["tool_calls"]
                assert len(calls) == 2
                assert [c["id"] for c in calls] == [m["tool_call_id"] for m in request[-2:]]
                assert len({c["id"] for c in calls}) == 2
                assert all("cards" in result["content"] for result in request[-2:])
                later = requests[i+1]
                assert later[:len(request)-2] == request[:-2]
                assert "cards" in later[-1]["content"]
                if capture and pressure:
                    assert f"m{number}/c1 m1" in later[-4]["content"], later[-4]
                    assert f"m{number}/c2 no matches" in later[-3]["content"], later[-3]
                else:
                    assert later[:len(request)] == request
    with closing(sqlite3.connect(state / "orux.db")) as db:
        count = 3 if pressure else 6
        assert db.execute("SELECT count(*) FROM conversation_calls").fetchone() == (count if capture else 0,)


def prefer(config, tokens):
    profiles = Path(config["ORUX_MODEL_PROFILES"])
    profile, = json.loads(profiles.read_text())
    profile.update(ContextTokens=32768, Sections=dict(preferredTokens=tokens))
    profiles.write_text(json.dumps([profile]))


def summary_fallback(state, last_call):
    def chat(request):
        if not request.get("tools"):
            return dict(role="assistant", content=" ")
        return dict(role="assistant", content="OK")

    with provider(state, chat=chat, window=32768) as (config, requests):
        prefer(config, 6000)
        if last_call:
            policy = state / "limits.json"
            policy.write_text(json.dumps(dict(calls=1)))
            config["ORUX_LIMITS"] = str(policy)
        with host(state, True, configuration=config) as api:
            api("brain/setup", identity="Atlas", instructions="Review work.", model="check")
            for i in range(3):
                reply = send(api, f"turn-{i}", "project", f"Decision {i} " + "a!" * 1800)
                assert reply["reply"] == "OK"
            assert len(requests) == (3 if last_call else 4)
            assert any(m["content"] == "Earlier memories: m1" for m in requests[-1])
            assert requests[-1][-1]["content"].startswith("Decision 2 ")


def tool_recovery(state):
    recovered = []

    def chat(request):
        messages = request["messages"]
        last = messages[-1]
        if last.get("content") == "Search":
            return call("search_memory", query="Larch")
        if last.get("content") == "Private":
            return call("read_memory", ids=["m1/c1", "m1/c2"])
        if last.get("content") == "Together":
            return call("read_memory", ids=["m1/c2", "m1", "m1/c1"])
        if last.get("content") == "Denied":
            return call("read_memory", ids=["m1", "m1/c999"])
        if last.get("content") == "Again":
            return call("read_memory", ids=["m1/c1"])
        if last["role"] == "tool":
            if last["tool_call_id"] == "call_search_memory":
                other = call("search_memory", query="Birch")
                other["tool_calls"][0]["id"] = "second"
                return other
            if last["tool_call_id"] == "second":
                return call("read_memory", ids=["m1/c1"])
            recovered.append(json.loads(json.loads(last["content"])["value"]))
        return dict(role="assistant", content="OK")

    with provider(state, chat=chat, window=32768) as (config, requests):
        prefer(config, 256)
        with host(state, True, configuration=config) as api:
            api("brain/setup", identity="Atlas", instructions="Review work.", model="check")
            send(api, "a", "project", "Search")
            assert any("m1/c1" in m.get("content", "") for m in requests[2])
            assert [m["tool_call_id"] for m in requests[2] if m["role"] == "tool"] == [
                "call_search_memory", "second"]
            assert "m1/c1 no matches" in requests[2][-3]["content"], requests[2][-3]
            assert requests[3][:len(requests[2])-1] == requests[2][:-1]
            assert "m1/c2 no matches" in requests[3][-3]["content"], requests[3][-3]
            assert "cards" in requests[2][-1]["content"]
            send(api, "b", "project", "Again")
            assert len(recovered) == 2 and recovered[0] == recovered[1]
            document, = recovered[0]["documents"]
            evidence = json.loads(document["content"])
            assert evidence["arguments"] == dict(query="Larch") and "result" in evidence
            send(api, "c", "project", "Together")
            docs = recovered[-1]["documents"]
            assert [d["id"] for d in docs] == ["m1/c2", "m1", "m1/c1"]
            assert json.loads(docs[0]["content"])["arguments"] == dict(query="Birch")
            assert docs[2]["content"] == document["content"]
            assert "alreadyInContext" not in recovered[-1]
            send(api, "d", "project", "Denied")
            assert recovered[-1] == {"error": "use_known_memory_ids"}
            send(api, "e", "separate", "Private")
            assert recovered[-1] == {"error": "use_known_memory_ids"}


def rolling_history(state):
    summaries = []

    def chat(request):
        if request["messages"][0]["content"].startswith("Summarise earlier exchanges"):
            assert not request.get("tools")
            summaries.append(request["messages"][-1]["content"])
            return dict(role="assistant", content=f"Keep decision {len(summaries)} from m1")
        if request["messages"][-1].get("content") == "Read original":
            return call("read_memory", ids=["m1"])
        return dict(role="assistant", content="OK")

    with provider(state, chat=chat, window=32768) as (config, requests):
        prefer(config, 6000)
        with host(state, True, configuration=config) as api:
            api("brain/setup", identity="Atlas", instructions="Review work.", model="check")
            for i in range(5):
                send(api, f"turn-{i}", "project", f"Decision {i} " + "a!" * 1800)
            assert len(summaries) >= 2
            assert "Keep decision 1" in summaries[1]
        with host(state, True, configuration=config) as api:
            send(api, "again", "project", "Continue")
            assert any(f"Keep decision {len(summaries)}" in m.get("content", "")
                       for m in requests[-1] if m["role"] == "assistant")
            assert not any("Decision 0 " in m.get("content", "") for m in requests[-1])
            send(api, "original", "project", "Read original")
            result = json.loads(json.loads(requests[-1][-1]["content"])["value"])
            assert result["documents"][0]["content"].startswith("Decision 0 ")
            send(api, "separate", "another", "Continue")
            assert all("Keep decision" not in m.get("content", "") for m in requests[-1])
    with closing(sqlite3.connect(state / "orux.db")) as db:
        links = db.execute("SELECT count(*) FROM graph_edges WHERE label='previous summary'")
        assert links.fetchone() == (len(summaries) - 1,)


def preferred_size(state):
    def chat(request):
        last = request["messages"][-1]
        if last["role"] == "user" and last["content"] == "Search":
            return call("search_memory", query="Larch")
        return dict(role="assistant", content="OK")

    with provider(state, chat=chat, window=32768) as (config, requests):
        prefer(config, 256)
        with host(state, True, configuration=config) as api:
            api("brain/setup", identity="Atlas", instructions="Review work.", model="check")
            send(api, "a", "project", "Search")
            send(api, "b", "project", "Follow up")
            assert [m["role"] for m in requests[-1] if m["role"] != "system"] == [
                "user", "assistant", "user"]
            send(api, "c", "project", "Continue")
            assert [m["content"] for m in requests[-1] if m["role"] != "system"] == [
                "Follow up", "OK", "Continue"]
            assert any(m["role"] == "system" and m["content"] == "Earlier memories: m1"
                       for m in requests[-1])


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
    with closing(sqlite3.connect(state / "orux.db")) as db:
        edges = db.execute("SELECT source,target FROM graph_edges WHERE kind='consultation'")
        assert edges.fetchall() == [("m2", "m1")]
        assert db.execute("SELECT id FROM graph_reads").fetchall() == [("m1",)]
        assert db.execute("SELECT sum(delivered) FROM graph_bodies").fetchone() == (len(pages),)


def exercise(state):
    views, pages = [], []
    entered, release = Event(), Event()
    prompts, searches, direct_reads = [], [], []

    def history():
        messages = [m for m in prompts[-1]["messages"] if m["role"] != "system"]
        assert messages[-1]["role"] == "user"
        assert messages[-1]["content"] == views[-1]
        pending = set()
        dialogue = []
        for message in messages:
            if "tool_calls" in message:
                assert not pending
                pending = {c["id"] for c in message["tool_calls"]}
            elif message["role"] == "tool":
                pending.remove(message["tool_call_id"])
            else:
                assert not pending
                dialogue.append(message)
        pairs = list(zip(dialogue[:-1:2], dialogue[1:-1:2], strict=True))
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
        if request["messages"][0]["content"].startswith("Summarise earlier exchanges"):
            # Exercise ID fallback when the summary provider returns an empty reply.
            return dict(role="assistant", content=" ")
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
        tool_history(Path(folder))
    for capture in (True, False):
        with tempfile.TemporaryDirectory() as folder:
            batch_history(Path(folder), capture, False)
    with tempfile.TemporaryDirectory() as folder:
        batch_history(Path(folder), True, True)
    with tempfile.TemporaryDirectory() as folder:
        tool_recovery(Path(folder))
    for last_call in (True, False):
        with tempfile.TemporaryDirectory() as folder:
            summary_fallback(Path(folder), last_call)
    with tempfile.TemporaryDirectory() as folder:
        rolling_history(Path(folder))
    with tempfile.TemporaryDirectory() as folder:
        preferred_size(Path(folder))
    with tempfile.TemporaryDirectory() as folder:
        correction_checks(Path(folder))
    with tempfile.TemporaryDirectory() as folder:
        paged_reads(Path(folder))
    with tempfile.TemporaryDirectory() as folder:
        exercise(Path(folder))
    print("Immediate context, pressure, read-back and restart checks passed")
