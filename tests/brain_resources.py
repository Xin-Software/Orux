"""Reconcile nested cognitive calls with actual provider requests after a restart."""
import json
from pathlib import Path
from threading import Event
import tempfile
import time

from brain import provider, wait
from callable_brain import call
from cognition import send
from workflow_invocation import host
from grants import client, scope
from operator_memory import rejected


def resources(api, **filters):
    page = api("brain/resources", **filters)
    rows = page["items"]
    while page.get("cursor"):
        page = api("brain/resources", cursor=page["cursor"], **filters)
        rows.extend(page["items"])
    return rows


def exercise(root):
    def chat(request):
        messages = request["messages"]
        if "ProbeAttribution" in str(messages):
            count = sum(m["role"] == "tool" for m in messages)
            if count < 4:
                return call("recall", query=["Quasar", "Falcon", "Nonexistent", "Nonexistent"][count])
        return dict(role="assistant", content="Done")

    with provider(root, chat=chat) as (config, messages):
        with host(root, True, configuration=config) as api:
            api("brain/setup", model="check", identity="Atlas", instructions="Answer.")
            notes = []
            for key in ("Quasar", "Falcon"):
                api("brain/send", eventId=key, conversationId="other", text=key, remember=True)
                notes.append(wait(api, "other", key)["runId"])
            receipt = send(api, "query", "work", "ProbeAttribution")
            assert len(messages) == 8, len(messages)
            same = [m["content"] for m in messages[7] if m["role"] == "tool"]
            assert same[-1] == same[-2]
            assert "Quasar" in str(messages[4]) and "Falcon" in str(messages[5])
            assert [s["runId"] for s in receipt["sources"]] == notes, receipt
            token = api("token/create", expiresAt=int(time.time()) + 60,
                        scopes=[scope("brain/history", "work")])
            with client(api, token["token"]) as restricted:
                rejected("forbidden", restricted, "brain/resources", eventId="query")
            before = resources(api, eventId="query")
            assert len(resources(api, layer="foreground")) == 7
            assert len(before) == 5
            coordinator = before[-1]
            assert coordinator["execution"]["runId"] == receipt["runId"]
            assert coordinator["usage"]["toolCalls"] == 4
            attempts = coordinator["usage"]["attempts"]
            assert len(attempts) == 5
            assert not attempts[0].get("prefixComparison")
            sizes = [a["sections"]["after"]["memory"] for a in attempts]
            assert all(a < b for a, b in zip(sizes, sizes[1:])), sizes
            assert all(a["sections"]["omittedBatches"] == 0 for a in attempts)
            for previous, current in zip(attempts, attempts[1:]):
                comparison = current["prefixComparison"]
                assert comparison["previous"] == previous["id"]
                assert comparison["commonBytes"] > 0 and comparison["firstChange"] == "execution", comparison
            assert all(a["model"] == "check" and a["activityId"] == "reason" for a in attempts)
            assert sum(row["usage"]["totals"]["calls"] for row in before) == len(attempts)
            assert sum(row["usage"]["totals"]["reportedInput"] for row in before) == 50
            assert sum(row["usage"]["totals"]["reportedOutput"] for row in before) == 30
            for index, child in enumerate(reversed(before[:-1])):
                assert child["execution"]["parent"] == receipt["runId"]
                recall, = child["usage"]["recalls"]
                assert [s["runId"] for s in recall["sources"]] == notes[index:index + 1]
                expected = {a["id"] for a in attempts[index + 1:]}
                assert set(recall["requests"]) == expected, recall
                assert not recall["ambiguousRequests"]
        with host(root, True, configuration=config) as api:
            assert resources(api, eventId="query") == before


def overlap(root, slots):
    from discovery import until
    blocked, release = Event(), Event()

    def chat(request):
        messages = request["messages"]
        turn = json.loads(next(m["content"] for m in messages if m["role"] == "user"))
        if turn["stage"] == "discovery":
            if messages[-1]["role"] != "tool":
                return call("recall", query="Falcon")
            blocked.set()
            assert release.wait(20)
        elif turn["eventId"] == "retained" and messages[-1]["role"] != "tool":
            return call("attend", contextId="Falcon")
        return dict(role="assistant", content="Ready")

    with provider(root, chat=chat) as (config, messages):
        config["ORUX_EXECUTION_SLOTS"] = str(slots)
        if slots == 2:
            from weekly import configure
            config = configure(root, config, 100000)
        with host(root, True, configuration=config) as api:
            api("brain/setup", model="check", identity="Atlas", instructions="Answer.")
            api("brain/discovery-install", intake="automatic")
            api("brain/discovery-control", action="budget", hourly=0)
            api("brain/discovery-control", action="resume")
            send(api, "retained", "work", "Falcon")
            assert send(api, "hello", "other", "Hi")["reply"] == "Ready"
            item, = api("brain/discovery")["items"]
            assert item["state"] == "pending" and len(messages) == 3
            api("brain/discovery-control", action="budget", hourly=2)
            try:
                assert blocked.wait(15), api("brain/discovery")
                if slots == 2:
                    active = api("brain/budget")
                    assert active["reservedTokens"] > 0 and active["reservedGbp"] > 0, active
                    assert active["usedTokens"] == 64
                assert send(api, "urgent", "other", "Urgent")["reply"] == "Ready"
                if slots == 2:
                    current = api("brain/budget")
                    assert current["reservedTokens"] == active["reservedTokens"]
                    assert current["remainingTokens"] == active["remainingTokens"] - 32
                assert api("brain/discovery")["items"][0]["state"] == "running"
            finally:
                release.set()
            until(lambda: api("brain/discovery")["items"][0]["state"] == "done")
            assert not api("brain/discovery")["budgetAvailable"]
            rows = resources(api, eventId="retained")
            assert len(rows) == 4
            direct = resources(api, itemId=item["id"])
            assert direct == [r for r in rows if r["execution"]["layer"] == "discovery"]
            assert sum(r["usage"]["totals"]["calls"] for r in direct) == 2
            assert sum(r["usage"]["totals"]["calls"] for r in resources(api)) == len(messages)
        with host(root, True, configuration=config) as api:
            assert api("brain/resources")["hourlyRequests"] == 2
            assert resources(api, itemId=item["id"]) == direct
            if slots == 2:
                settled = api("brain/budget")
                assert settled["reservedTokens"] == settled["reservedGbp"] == 0
                totals = [r["usage"]["totals"] for r in resources(api)]
                actual = sum(t["reportedInput"] + t["reportedOutput"] for t in totals)
                assert settled["usedTokens"] == actual == len(messages) * 16
                assert settled["remainingTokens"] == 100000 - actual
                assert settled["calculatedGbp"] == 0.000476


def exhausted(root):
    """A rejected reservation makes no provider request. A later retry still counts earlier work."""
    import sqlite3
    from discovery import until
    from workflow_invocation import state_directory

    def chat(request):
        messages = request["messages"]
        turn = json.loads(next(m["content"] for m in messages if m["role"] == "user"))
        if messages[-1]["role"] != "tool":
            if turn["stage"] == "discovery":
                return call("recall", query="Falcon")
            return call("attend", contextId="Falcon")
        return dict(role="assistant", content="Done")

    with provider(root, chat=chat) as (config, messages):
        with host(root, True, configuration=config) as api:
            api("brain/setup", model="check", identity="Atlas", instructions="Answer.")
            api("brain/discovery-install", intake="automatic", hourly=1)
            send(api, "attempt", "work", "Falcon")
            api("brain/discovery-control", action="resume")
            def stopped():
                item, = api("brain/discovery")["items"]
                return item if item["attempts"] and item["state"] != "running" else None
            item = until(stopped)
            assert item["state"] == "pending", item
            assert len(messages) == 3 and not api("brain/discovery")["budgetAvailable"]
        # Advance only the retry due time. Keep real accounting timestamps.
        with sqlite3.connect(state_directory(root) / "orux.db") as db:
            db.execute("UPDATE discovery_items SET due=unixepoch() WHERE id=?", (item["id"],))
        with host(root, True, configuration=config) as api:
            assert api("brain/resources")["hourlyRequests"] == 1
            api("brain/discovery-control", action="budget", hourly=3)
            until(lambda: api("brain/discovery")["items"][0]["state"] == "done")
            rows = resources(api, itemId=item["id"])
            assert len({r["execution"]["root"] for r in rows}) == 2
            assert sum(r["usage"]["totals"]["calls"] for r in rows) == 3
            assert len(messages) == 5 and api("brain/resources")["hourlyRequests"] == 3


def inspect_pressure(root):
    """Both layers can inspect their own work under runtime memory pressure."""
    from discovery import until

    probes = {}

    def chat(request):
        messages = request["messages"]
        turn = json.loads(next(m["content"] for m in messages if m["role"] == "user"))
        if turn.get("eventId") == "question" and messages[-1]["role"] != "tool":
            return call("attend", contextId="work")
        if messages[-1].get("tool_call_id") == "call_attend":
            return call("progress")
        if messages[-1]["role"] == "tool":
            value = json.loads(json.loads(messages[-1]["content"])["value"])
            probes[turn["stage"]] = turn, value
            return dict(role="assistant", content="Done")
        if turn.get("eventId") == "routine":
            return dict(role="assistant", content="OK")
        return call("progress")

    with provider(root, chat=chat, window=16384) as (config, messages):
        config["DOTNET_GCHighMemPercent"] = "1"
        with host(root, True, configuration=config) as api:
            api("brain/setup", profile="none", model="check", identity="Atlas", instructions="Answer.")
            # The progress tool samples the GC after the prompt is built. Establish pressure
            # before the measured turns so that the first collection cannot race the prompt.
            for index in range(12):
                send(api, f"warmup-{index}", "warmup", "Check memory.")
                memory = probes["operator"][1]["runtime"]["lastCollection"]
                if memory and memory["loadBytes"] >= memory["highLoadBytes"] > 0:
                    break
            else:
                raise AssertionError(f"Could not establish memory pressure: {memory}")
            probes.clear()
            baseline = len(messages)
            api("brain/discovery-install", intake="automatic")
            assert send(api, "routine", "same", "Hi")["reply"] == "OK"
            assert len(messages) - baseline == 1
            api("brain/send", eventId="question", conversationId="work", text="Check", remember=True)
            foreground = wait(api, "work", "question")
            api("brain/discovery-control", action="resume")
            until(lambda: api("brain/discovery")["items"][0]["state"] == "done")
            assert len(messages) - baseline == 6
            assert probes["operator"][1]["progress"]["runId"] == foreground["runId"]
            for stage, layer in [("operator", "foreground"), ("discovery", "discovery")]:
                turn, value = probes[stage]
                assert "allowance" not in turn and "resetAt" not in value
                assert "operatingTokens" not in value
                assert value["progress"]["layer"] == layer
                assert value["progress"]["environment"] == "none"
                assert value["progress"]["context"]["limit"] == 16384
                assert value["progress"]["usage"]["calls"] == (2 if layer == "foreground" else 1)
                assert value["pressure"]["storage"]["allocatedPages"] > 0
                assert value["runtime"]["processors"] > 0
                memory = value["runtime"]["lastCollection"]
                assert memory and memory["loadBytes"] >= memory["highLoadBytes"] > 0, memory
                assert "memory" in turn["runtimePressure"]
            assert not probes["discovery"][1]["progress"]["commands"]
            effort = probes["discovery"][0]["originEffort"]
            assert effort["inputTokens"] == 30 and effort["outputTokens"] == 18, effort
            assert effort["nonzeroExits"] == effort["afterFirstFailureTokens"] == 0
            assert effort["reviewTokens"] == effort["discoveryTokens"] == 0


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as directory:
        inspect_pressure(Path(directory))
    with tempfile.TemporaryDirectory() as directory:
        exercise(Path(directory))
    with tempfile.TemporaryDirectory() as directory:
        exhausted(Path(directory))
    for count in (1, 2):
        with tempfile.TemporaryDirectory() as directory:
            overlap(Path(directory), count)
