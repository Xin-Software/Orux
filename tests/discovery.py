"""Exercise optional Discovery through the real protected activation and ordinary tools."""
import json
from pathlib import Path
import tempfile
import time

from brain import provider
from callable_brain import call
from cognition import send
from workflow_invocation import host


def until(check):
    deadline = time.monotonic() + 40
    while time.monotonic() < deadline:
        result = check()
        if result:
            return result
        time.sleep(.05)
    raise AssertionError("Discovery did not make progress")


def exercise(state):
    calls = []

    def chat(request):
        messages = request["messages"]
        turn = json.loads(next(m["content"] for m in messages if m["role"] == "user"))
        calls.append(turn)
        if turn["stage"] == "discovery":
            assert "shell" not in str([t["function"]["name"] for t in request["tools"]])
            assert turn["origin"] == "news"
            assert "Wednesday" in str(turn)
            if messages[-1]["role"] != "tool":
                return call("remember", finding="Zephyr ships Wednesday", scope="site",
                            uncertainty="current schedule")
            return dict(role="assistant", content="Done")
        if turn["eventId"] == "news" and messages[-1]["role"] != "tool":
            return call("attend", contextId="zephyr")
        return dict(role="assistant", content="OK")

    with provider(state, chat=chat) as (config, _):
        with host(state, True, configuration=config) as api:
            api("brain/setup", model="check", identity="Atlas", instructions="Check.")
            assert not api("brain/discovery")["configured"]
            assert api("brain/discovery-install")["paused"]
            assert send(api, "ack", "a", "Thanks")["reply"] == "OK"
            assert len(calls) == 1 and not api("brain/discovery")["items"]
            send(api, "news", "a", "Zephyr ships Wednesday")
            send(api, "news", "a", "Zephyr ships Wednesday")
            assert len(api("brain/discovery")["items"]) == 1
            assert not api("document/search", query="Zephyr")["items"]
        with host(state, True, configuration=config) as api:
            api("brain/discovery-control", action="resume")
            until(lambda: api("brain/discovery")["items"][0]["state"] == "done")
            doc, = api("document/search", query="Zephyr")["items"]
            assert doc["evidenceEvents"] == ["news"], doc
            assert len(api("brain/history", conversationId="a")) == 2
            assert len(calls) == 5




def coalesce(state):
    from brain_resources import resources
    from threading import Event
    started, release = Event(), Event()
    batches = []

    def chat(request):
        messages = request["messages"]
        turn = json.loads(next(m["content"] for m in messages if m["role"] == "user"))
        if turn["stage"] == "discovery":
            batches.append(turn)
            if len(batches) == 1:
                started.set()
                assert release.wait(30)
            return dict(role="assistant", content="Done")
        if messages[-1]["role"] != "tool":
            return call("attend", contextId="deployment")
        return dict(role="assistant", content="OK")

    with provider(state, chat=chat) as (config, _), host(state, True, configuration=config) as api:
        api("brain/setup", model="check", identity="Atlas", instructions="Check.")
        api("brain/discovery-install")
        for event in ("one", "two"):
            send(api, event, "a", "Deploy")
        item, = api("brain/discovery")["items"]
        api("brain/discovery-control", action="resume")
        try:
            assert started.wait(15)
            send(api, "three", "a", "Deploy")
            assert len(api("brain/discovery")["items"]) == 2
        finally:
            release.set()
        until(lambda: all(q["state"] == "done" for q in api("brain/discovery")["items"]))
        assert [b["origin"] for b in batches] == ["one", "three"]
        assert [r["eventId"] for r in batches[0]["related"]] == ["two"]
        assert batches[0]["observation"]["runId"] != batches[0]["related"][0]["runId"]
        rows = resources(api, eventId="two", layer="discovery")
        assert len(rows) == 1 and rows[0]["execution"]["itemId"] == item["id"]


def interrupted(state, after_write):
    from threading import Event
    blocked, release = Event(), Event()
    from operator_memory import rejected

    def chat(request):
        messages = request["messages"]
        turn = json.loads(next(m["content"] for m in messages if m["role"] == "user"))
        if turn["stage"] == "discovery":
            if after_write and messages[-1]["role"] != "tool":
                return call("remember", finding="New Zephyr release", scope="site", uncertainty="open")
            blocked.set()
            assert release.wait(30)
        elif messages[-1]["role"] != "tool":
            return call("attend", contextId="deployment")
        return dict(role="assistant", content="OK")

    with provider(state, chat=chat) as (config, requests):
        try:
            with host(state, True, configuration=config) as api:
                api("brain/setup", model="check", identity="Atlas", instructions="Check.")
                api("brain/discovery-install")
                send(api, "update", "a", "Zephyr")
                api("brain/discovery-control", action="resume")
                assert blocked.wait(15)
                item, = api("brain/discovery")["items"]
                assert item["state"] == "running"
        finally:
            release.set()
        count = len(requests)
        with host(state, True, configuration=config) as api:
            until(lambda: api("brain/discovery")["items"][0]["state"] != "running")
            recovered, = api("brain/discovery")["items"]
            assert recovered["state"] == "uncertain", recovered
            assert len(requests) == count
            rejected("discovery_conflict", api, "brain/discovery-control", action="retry", id=item["id"])
            api("brain/discovery-control", action="discard", id=item["id"])
            assert len(api("document/search", query="Zephyr")["items"]) == int(after_write)
            api("brain/discovery-control", action="pause")
            send(api, "update", "a", "Zephyr")
            assert len(api("brain/history", conversationId="a")) == 1
            assert len(requests) == count


def defer_interest(state):
    import sqlite3
    from workflow_invocation import state_directory
    from datetime import datetime, timezone, timedelta

    def chat(request):
        messages = request["messages"]
        turn = json.loads(next(m["content"] for m in messages if m["role"] == "user"))
        if turn["stage"] == "discovery":
            return dict(role="assistant", content=json.dumps(dict(
                disposition="deferred", reason="wait for documentation",
                wake=(datetime.now(timezone.utc) + timedelta(hours=1)).isoformat())))
        if messages[-1]["role"] != "tool":
            return call("interest", topic="zephyr", motivation="Check protocol")
        return dict(role="assistant", content="OK")

    with provider(state, chat=chat) as (config, requests):
        with host(state, True, configuration=config) as api:
            api("brain/setup", model="check", identity="Atlas", instructions="Check.")
            api("brain/discovery-install")
            send(api, "question", "a", "Protocol?")
            api("brain/discovery-control", action="resume")
            until(lambda: api("brain/discovery")["items"][0]["detail"] == "wait for documentation")
            item, = api("brain/discovery")["items"]
            assert item["state"] == "pending" and item["due"] > time.time() + 3500
        with sqlite3.connect(state_directory(state) / "orux.db") as db:
            db.execute("UPDATE discovery_items SET created=unixepoch()-604801,due=0")
        with host(state, True, configuration=config) as api:
            until(lambda: api("brain/discovery")["items"][0]["state"] == "expired")
            assert len(requests) == 3


def forgotten(state):
    def chat(request):
        if request["messages"][-1]["role"] != "tool":
            return call("remember", finding="Zephyr changed", scope="site", uncertainty="possible")
        return dict(role="assistant", content="OK")

    with provider(state, chat=chat) as (config, requests), host(state, True, configuration=config) as api:
        api("brain/setup", model="check", identity="Atlas", instructions="Check.")
        api("brain/discovery-install")
        send(api, "finding", "a", "Zephyr")
        item, = api("brain/discovery")["items"]
        assert item["reason"] == "finding" and item["state"] == "pending"
        api("document/forget", id=item["reference"], expectedRevision=1)
        api("brain/discovery-control", action="resume")
        until(lambda: api("brain/discovery")["items"][0]["state"] == "expired")
        assert len(requests) == 2


def signals(state):
    """No polling or direct delivery. A single material signal reaches the next operator turn."""
    seen = []
    def chat(request):
        messages = request["messages"]
        turn = json.loads(next(m["content"] for m in messages if m["role"] == "user"))
        tools = [json.loads(json.loads(m["content"])["value"])
                 for m in messages if m["role"] == "tool"]
        if turn["stage"] == "discovery":
            if not tools:
                return call("remember", finding="Zephyr changed", scope="site", uncertainty="possible")
            if len(tools) < 3:
                return call("signal", id=tools[0]["id"], revision=1, relevance="Verify version")
            assert tools[1:] == [{"added": 1}, {"added": 0}], tools
        elif turn["eventId"] == "source":
            if not tools:
                return call("attend", contextId="release")
        else:
            seen.append(turn.get("attentionSignals", []))
        return dict(role="assistant", content="OK")
    with provider(state, chat=chat) as (config, _), host(state, True, configuration=config) as api:
        api("brain/setup", model="check", identity="Atlas", instructions="Check.")
        api("brain/discovery-install")
        api("brain/discovery-control", action="resume")
        send(api, "source", "a", "Zephyr")
        until(lambda: api("brain/discovery")["items"][0]["state"] == "done")
        assert len(api("brain/history", conversationId="a")) == 1
        send(api, "other", "b", "Latest?")
        send(api, "again", "c", "Other?")
        assert len(seen[0]) == 1 and seen[0][0]["relevance"] == "Verify version", seen
        assert "Zephyr changed" in seen[0][0]["evidence"]["excerpt"]
        assert not seen[1] and len(api("brain/discovery")["items"]) == 1


if __name__ == "__main__":
    for scenario in (exercise, signals, forgotten, coalesce, defer_interest, lambda p: interrupted(p, False),
                     lambda p: interrupted(p, True)):
        with tempfile.TemporaryDirectory() as folder:
            scenario(Path(folder))
