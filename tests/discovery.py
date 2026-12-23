"""Exercise optional Discovery through the real protected activation and ordinary tools."""
import json
from pathlib import Path
import tempfile
import time

from brain import provider
from callable_brain import call
from cognition import send
from workflow_invocation import host


def until(check, timeout=40):
    deadline = time.monotonic() + timeout
    while time.monotonic() < deadline:
        result = check()
        if result:
            return result
        time.sleep(.05)
    raise AssertionError("Discovery did not make progress")


def expected_friction(state, intake="automatic", investigate=False):
    visits = []

    def chat(request):
        messages = request["messages"]
        turn = json.loads(next(m["content"] for m in messages if m["role"] == "user"))
        if turn.get("eventId") in ("assess", "after") and messages[-1]["role"] != "tool":
            visits.append(turn["opportunities"]["pending"])
            if investigate and turn["eventId"] == "assess":
                return call("interest", topic="Earlier retry", motivation="Assess build delay")
        if turn["stage"] == "discovery":
            if turn.get("reason") == "observation" or investigate:
                visits.append(turn)
            return dict(role="assistant", content="Done")
        if turn["stage"] == "prediction":
            assert turn["obligation"]["promise"]["desiredOutcome"] == "No retries"
            return dict(role="assistant", content=json.dumps(dict(
                evaluation="confirmed", explanation="Repeated work", improvement=True)))
        if turn["eventId"] == "build" and messages[-1]["role"] != "tool":
            return call("attend", contextId="builds")
        return dict(role="assistant", content="OK")

    with provider(state, chat=chat) as (config, _), host(state, True, configuration=config) as api:
        api("brain/setup", model="check", identity="Atlas", instructions="Check.")
        api("brain/discovery-install", intake=intake)
        send(api, "build", "a", "Begin build")
        api("brain/promise", id="delay", sourceEventId="build", promise=dict(
            objective="Build", criteria="Check retries", eventId="result",
            prediction="One retry", confidence=80, desiredOutcome="No retries"))
        send(api, "result", "b", "Built with one retry")
        until(lambda: api("brain/promises", id="delay")[0].get("evaluation") == "confirmed")
        api("brain/discovery-control", action="resume")
        if intake == "agent":
            send(api, "assess", "a", "Check status")
            if investigate:
                until(lambda: len(visits) == 2)
                cue, = visits[1]["priorOpportunities"]
                assert visits[1]["origin"] == "assess" and cue["origin"] == "build"
                assert cue["review"] == "Repeated work" and cue["effort"]["reviewTokens"] == 16
                return
            send(api, "after", "a", "Thanks")
            pending, after = visits
            cue, = pending
            assert cue["origin"] == "build" and cue["review"] == "Repeated work", cue
            assert cue["effort"]["inputTokens"] == 20 and not after
            assert not api("brain/discovery")["items"]
            return
        until(lambda: visits)
        assert visits[0]["improvement"] == "Repeated work"
        assert visits[0]["review"]["promise"]["desiredOutcome"] == "No retries"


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
            assert api("brain/discovery-install", intake="automatic")["paused"]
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
        api("brain/discovery-install", intake="automatic")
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
            if turn["origin"] == "independent":
                return dict(role="assistant", content="OK")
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
                api("brain/discovery-install", intake="automatic")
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
            send(api, "independent", "b", "Separate")
            until(lambda: any(i["state"] == "done" and i["origin"] == "independent"
                              for i in api("brain/discovery")["items"]))
            assert len(requests) == count + 3
            assert any(i["state"] == "uncertain" for i in api("brain/discovery")["items"])
            count = len(requests)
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
            api("brain/discovery-install", intake="automatic")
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


def continuation(state):
    """Save progress, signal and request a follow-up before four independent deferrals."""
    import sqlite3
    from datetime import datetime, timezone, timedelta
    from workflow_invocation import state_directory

    steps, children = [], []

    def chat(request):
        messages = request["messages"]
        turn = json.loads(next(m["content"] for m in messages if m["role"] == "user"))
        results = [json.loads(json.loads(m["content"])["value"])
                   for m in messages if m["role"] == "tool"]
        if turn["stage"] != "discovery":
            if not results:
                return call("attend", contextId="deployment")
        elif turn.get("parent"):
            children.append(turn["parent"])
        elif len(steps) < 4:
            if not steps:
                if not results:
                    return call("remember", finding="Zephyr changed", scope="site", uncertainty="possible")
                if len(results) == 1:
                    return call("signal", id=results[0]["id"], revision=1, relevance="Verify version")
                if len(results) == 2:
                    return call("interest", topic="Zephyr", motivation="Follow up")
            steps.append(turn)
            return dict(role="assistant", content=json.dumps(dict(
                disposition="deferred", reason=f"checkpoint {len(steps)}",
                wake=(datetime.now(timezone.utc) + timedelta(hours=1)).isoformat())))
        else:
            steps.append(turn)
        return dict(role="assistant", content="Done")

    with provider(state, chat=chat) as (config, _):
        for index in range(5):
            with host(state, True, configuration=config) as api:
                if not index:
                    api("brain/setup", model="check", identity="Atlas", instructions="Check.")
                    api("brain/discovery-install", intake="automatic")
                    send(api, "source", "a", "Zephyr")
                    api("brain/discovery-control", action="resume")
                def current():
                    return next(i for i in api("brain/discovery")["items"] if not i["parent"])
                until(lambda: current()["attempts"] > index and current()["state"] != "running")
                item = current()
                if index == 4:
                    assert item["state"] == "done", item
                    assert len(api("document/search", query="Zephyr")["items"]) == 1
                    break
                assert item["state"] == "pending" and item["due"] > time.time() + 3500, item
                until(lambda: any(i["parent"] and i["state"] == "done"
                                  for i in api("brain/discovery")["items"]))
                assert item["failures"] == 0
            with sqlite3.connect(state_directory(state) / "orux.db") as db:
                db.execute("UPDATE discovery_items SET due=0 WHERE id=?", (item["id"],))
        assert children == [item["id"]]
        assert len({s["activation"] for s in steps}) == 5
        assert all(s["progress"]["signal"] and s["progress"]["followup"] for s in steps[1:])
        assert [s["previous"] for s in steps[1:]] == [f"checkpoint {i}" for i in range(1, 5)]


def saturated(state):
    import sqlite3
    from workflow_invocation import state_directory

    def chat(request):
        messages = request["messages"]
        turn = json.loads(next(m["content"] for m in messages if m["role"] == "user"))
        if turn["stage"] != "discovery" and messages[-1]["role"] != "tool":
            return call("attend", contextId="deployment")
        return dict(role="assistant", content="OK")

    with provider(state, chat=chat) as (config, requests):
        with host(state, True, configuration=config) as api:
            api("brain/setup", model="check", identity="Atlas", instructions="Check.")
            api("brain/discovery-install", intake="automatic", hourly=0)
        with sqlite3.connect(state_directory(state) / "orux.db") as db:
            db.executemany("INSERT INTO discovery_items(id,origin,reason,state,created,due,reference,revision) "
                           "VALUES(?,?,'experience','pending',0,0,'',0)", [(str(i), str(i)) for i in range(256)])
        with host(state, True, configuration=config) as api:
            send(api, "new", "a", "Zephyr")
            assert api("brain/discovery")["overflow"] == 1
        with sqlite3.connect(state_directory(state) / "orux.db") as db:
            db.execute("UPDATE discovery_items SET state='failed' WHERE origin!='new'")
        with host(state, True, configuration=config) as api:
            assert api("brain/discovery-install", intake="automatic")["hourly"] == 0
            api("brain/discovery-control", action="resume")
            api("brain/discovery-control", action="unthrottle")
            until(lambda: any(i["origin"] == "new" and i["state"] == "done"
                              for i in api("brain/discovery", offset=256)["items"]))
            assert len(requests) == 3


def capacity_wait(state):
    """A spent throttle suspends the investigation without repeating its saved finding."""
    import sqlite3
    from datetime import datetime, timezone, timedelta
    from workflow_invocation import state_directory

    activations = []

    def chat(request):
        messages = request["messages"]
        turn = json.loads(next(m["content"] for m in messages if m["role"] == "user"))
        if turn["stage"] == "discovery":
            activations.append(turn)
            if len(activations) == 1:
                return dict(role="assistant", content=json.dumps(dict(
                    disposition="deferred", reason="Check Zephyr before reporting",
                    wake=(datetime.now(timezone.utc) + timedelta(hours=1)).isoformat())))
            if len(activations) == 2:
                return call("remember", finding="Zephyr changed", scope="site", uncertainty="possible")
        elif messages[-1]["role"] != "tool":
            return call("attend", contextId="deployment")
        return dict(role="assistant", content="Done")

    with provider(state, chat=chat) as (config, _):
        with host(state, True, configuration=config) as api:
            api("brain/setup", model="check", identity="Atlas", instructions="Check.")
            api("brain/discovery-install", intake="automatic", hourly=2)
            send(api, "source", "a", "Zephyr")
            api("brain/discovery-control", action="resume")
            until(lambda: api("brain/discovery")["items"][0]["detail"] ==
                  "Check Zephyr before reporting")
        with sqlite3.connect(state_directory(state) / "orux.db") as db:
            db.execute("UPDATE discovery_items SET due=0")
        with host(state, True, configuration=config) as api:
            def stopped():
                item, = api("brain/discovery")["items"]
                return item if item["attempts"] == 2 and item["state"] != "running" else None
            item = until(stopped)
            assert item["state"] == "pending" and item["failures"] == 0, item
            assert item["detail"] == "discovery_request_limit", item
        with host(state, True, configuration=config) as api:
            api("brain/discovery-control", action="budget", hourly=3)
            until(lambda: api("brain/discovery")["items"][0]["state"] == "done")
            saved, = api("document/search", query="Zephyr")["items"]
            assert len({a["activation"] for a in activations}) == 3
            assert activations[2]["previous"] == "Check Zephyr before reporting"
            doc, = activations[2]["progress"]["documents"]
            assert doc["id"] == saved["id"] and doc["revision"] == 1


def speculative(state):
    def chat(request):
        messages = request["messages"]
        turn = json.loads(next(m["content"] for m in messages if m["role"] == "user"))
        if turn["stage"] == "discovery":
            if messages[-1]["role"] != "tool":
                return call("interest", topic="Zephyr", motivation="Investigate")
            return dict(role="assistant", content='{"disposition":"failed","reason":"stop"}')
        if messages[-1]["role"] != "tool":
            return call("attend", contextId="deployment")
        return dict(role="assistant", content="OK")

    with provider(state, chat=chat) as (config, requests), host(state, True, configuration=config) as api:
        api("brain/setup", model="check", identity="Atlas", instructions="Check.")
        api("brain/discovery-install", intake="automatic")
        send(api, "source", "a", "Zephyr")
        api("brain/discovery-control", action="resume")
        until(lambda: any(i["state"] == "failed" for i in api("brain/discovery")["items"]))
        item, child = api("brain/discovery")["items"]
        assert child["parent"] == item["id"] and child["state"] == "discarded"
        assert len(requests) == 4


def forgotten(state):
    def chat(request):
        if request["messages"][-1]["role"] != "tool":
            return call("remember", finding="Zephyr changed", scope="site", uncertainty="possible")
        return dict(role="assistant", content="OK")

    with provider(state, chat=chat) as (config, requests), host(state, True, configuration=config) as api:
        api("brain/setup", model="check", identity="Atlas", instructions="Check.")
        api("brain/discovery-install", intake="automatic")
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
        api("brain/discovery-install", intake="automatic")
        api("brain/discovery-control", action="resume")
        send(api, "source", "a", "Zephyr")
        until(lambda: api("brain/discovery")["items"][0]["state"] == "done")
        assert len(api("brain/history", conversationId="a")) == 1
        send(api, "other", "b", "Latest?")
        send(api, "again", "c", "Other?")
        assert len(seen[0]) == 1 and seen[0][0]["relevance"] == "Verify version", seen
        assert "Zephyr changed" in seen[0][0]["evidence"]["excerpt"]
        assert not seen[1] and len(api("brain/discovery")["items"]) == 1


def opportunities(state):
    """An assessment remains idle until another incident changes the value of pursuit."""
    visits, results = [], []

    def chat(request):
        messages = request["messages"]
        turn = json.loads(next(m["content"] for m in messages if m["role"] == "user"))
        if messages[-1]["role"] == "tool":
            results.append(json.loads(json.loads(messages[-1]["content"])["value"]))
            return dict(role="assistant", content="Done")
        if turn["stage"] == "discovery":
            visits.append(turn)
            topic = turn["interest"]["topic"]
            tangent = {"Daily builds": "Cache", "Cache": "Invalidation",
                       "Invalidation": "Cache"}.get(topic)
            if tangent:
                return call("interest", topic=tangent, motivation="Related protocol",
                            opportunity="Build friction")
            return dict(role="assistant", content="Done")
        if turn["eventId"] in ("scratch", "drop"):
            return call("interest", topic="Old report", motivation=turn["message"],
                        priority="dormant" if turn["eventId"] == "drop" else "normal",
                        opportunity="Expired draft")
        topic, priority = {"rare": ("Monthly builds", "dormant"), "spare": ("Style", "low"),
                           "daily": ("Daily builds", "normal"), "loss": ("Data loss", "high")}[turn["eventId"]]
        return call("interest", topic=topic, priority=priority, motivation=turn["message"],
                    opportunity="Build friction" if priority in ("dormant", "normal") else topic)

    with provider(state, chat=chat) as (config, _):
        with host(state, True, configuration=config) as api:
            api("brain/setup", model="check", identity="Atlas", instructions="Check.")
            api("brain/discovery-install", intake="automatic")
            for _ in range(2):
                send(api, "rare", "a", "Two manual setup steps once a month")
            item, = api("brain/discovery")["items"]
            assert item["state"] == "done" and item["attempts"] == 0, item
        with host(state, True, configuration=config) as api:
            send(api, "scratch", "a", "Investigate report")
            send(api, "drop", "b", "The report no longer applies")
            drafts = [q for q in api("brain/discovery")["items"]
                      if q["opportunity"] == "Expired draft"]
            assert len(drafts) == 2 and all(
                q["state"] == "done" and q["attempts"] == 0 for q in drafts), drafts
            send(api, "spare", "a", "Check formatting")
            send(api, "daily", "b", "Two manual setup steps every day")
            send(api, "loss", "a", "Only backup damaged")
            api("brain/discovery-control", action="resume")
            until(lambda: all(q["state"] == "done" for q in api("brain/discovery")["items"]))
            assert [v["interest"]["topic"] for v in visits] == [
                "Data loss", "Daily builds", "Cache", "Invalidation", "Style"], visits
            assert [s["eventId"] for s in visits[0]["graph"]["block"]] == [
                "rare", "scratch", "spare", "loss"]
            assert not any(q["origin"] == "loss" and q["reason"] == "experience"
                           for q in api("brain/discovery")["items"])
            assert visits[2]["parent"] == visits[1]["itemId"]
            assert visits[3]["parent"] == visits[2]["itemId"]
            assert results[-1]["error"] == "interest_cycle", results
            assessment, = [a for a in visits[3]["assessments"] if a["opportunity"] == "Build friction"]
            assert assessment["origins"] == 2 and assessment["latestOrigin"] == "daily"


if __name__ == "__main__":
    for scenario in (expected_friction, lambda p: expected_friction(p, "agent"),
                     lambda p: expected_friction(p, "agent", True), opportunities, exercise,
                     continuation, saturated, speculative, capacity_wait, signals,
                     forgotten, coalesce, defer_interest, lambda p: interrupted(p, False),
                     lambda p: interrupted(p, True)):
        with tempfile.TemporaryDirectory() as folder:
            scenario(Path(folder))
