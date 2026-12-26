"""Exercise cross-subject comparison through the supplied editable workflow."""
import json
from pathlib import Path
import tempfile

from brain import provider
from cognition import send
from workflow_invocation import host


def compare(state):
    evidence = []
    decisions = []

    def respond(turn):
        if turn.get("stage") == "attention":
            return json.dumps(dict(contextId=turn["conversationId"], query="Zephyr"))
        if turn.get("stage") == "reflection":
            evidence.append(turn)
            page = turn["context"]
            comparison = turn["comparison"]
            # The scripted reviewer groups incident reports by the supplied test number.
            incidents = {}
            for r in comparison["experiences"]:
                if "test #" in r["message"]:
                    incidents[r["message"].split("#")[1].split()[0]] = r["eventId"]
            sources = list(incidents.values())
            change = dict(name="adapter", version=1, payload=dict(rule="Zephyr requires copper"),
                          sources=sources)
            if comparison["documents"]:
                old = comparison["documents"][0]
                change.update(id=old["id"], expectedRevision=old["revision"],
                              payload=dict(rule="Zephyr now accepts tin. Recheck older copper advice."))
                if page["id"] == "fabrication":
                    change.update(sources=[page["turns"][0]["eventId"], "unknown-source"])
            else:
                change["definition"] = dict(name="adapter", version=1, schema=dict(type="object",
                    properties=dict(rule=dict(type="string")), required=["rule"]))
            return json.dumps(dict(contextId=page["id"], expectedRevision=page["revision"],
                events=[r["eventId"] for r in page["turns"]], level="condensed",
                summary="Finished", learning=[change]))
        decisions.append(turn)
        if turn["message"].startswith("Done"):
            return json.dumps(dict(disposition="handled", reply="Finished",
                                   reflect=turn["history"]["id"], compare="Zephyr"))
        return "Received"

    with provider(state, respond=respond) as (config, _), host(state, True, configuration=config) as api:
        api("brain/setup", template="sequential", recallLimit=8, identity="Engineer", instructions="Inspect components.", model="check")
        send(api, "north", "north", "Zephyr test #1 required copper")
        send(api, "duplicate", "other", "Zephyr test #1 required copper again (same incident)")
        send(api, "south", "south", "Zephyr test #2 required copper")
        send(api, "done", "south", "Done with the second inspection")
        assert evidence and "comparison" in evidence[0], evidence
        original = evidence[0]["comparison"]["experiences"]
        assert [x["eventId"] for x in original].count("north") == 1
        assert "duplicate" in [x["eventId"] for x in original]
        send(api, "west", "west", "Zephyr test #3 now accepts tin")
        send(api, "recheck", "west", "Done with the third inspection")
        send(api, "inspect", "new", "Which adapter for Zephyr?")
        latest, = decisions[-1]["documents"]
        assert latest["revision"] == 2 and "tin" in latest["evidence"]["rule"]
        assert set(latest["evidenceEvents"]) == {"north", "south", "west"}
        old = api("document/read", id=latest["id"], revision=1)
        assert old["payload"]["rule"] == "Zephyr requires copper"
        assert not api("brain/beliefs", topic="Zephyr")

        # A fabricated reference or an update supported only by old sources must
        # roll back the learning checkpoint without discarding the valid reply.
        for subject in ("fabrication", "repeat"):
            send(api, subject, subject, "Review the existing conclusion.")
            result = send(api, "check-" + subject, subject, "Done reviewing.")
            assert result["reply"] == "Finished"
            assert api("document/read", id=latest["id"])["revision"] == 2
            history = api("brain/context-history", contextId=subject)
            assert not any(t["evaluated"] for t in history["turns"])


def comparison_budget(state):
    compared = []

    def respond(turn):
        if turn.get("stage") == "attention":
            return "{}"
        if turn.get("stage") == "reflection":
            compared.extend(turn["comparison"]["documents"])
            return json.dumps(dict(contextId="east", expectedRevision=turn["context"]["revision"],
                events=["new"], level="reduced", summary="Checked", learning=[]))
        if turn["eventId"] == "small":
            record = dict(name="check", version=1, payload=dict(result="Zephyr baseline"))
            record["definition"] = dict(name="check", version=1, schema=dict(type="object",
                properties=dict(result=dict(type="string")), required=["result"]))
        elif turn["eventId"] == "large":
            record = dict(name="check", version=1, payload=dict(result="Zephyr" + " " * 9000))
        else:
            return json.dumps(dict(disposition="handled", reply="Checked", reflect="east", compare="Zephyr"))
        return json.dumps(dict(disposition="handled", reply="Saved", learning=[record]))

    with provider(state, respond=respond) as (config, _), host(state, True, configuration=config) as api:
        api("brain/setup", template="sequential", identity="Engineer", instructions="Compare observations.", model="check")
        send(api, "small", "west", "Baseline")
        send(api, "large", "west", "Detailed measurement")
        results = api("document/search", query="Zephyr", personal=True)["items"]
        assert len(results) == 2 and len(results[0]["payload"]["result"]) > 8192
        send(api, "new", "east", "Check a new measurement")
        assert [d["payload"]["result"] for d in compared] == ["Zephyr baseline"]


def backlog(state):
    reflected = []

    def respond(turn):
        if turn.get("stage") == "attention":
            return "{}"
        if turn.get("stage") == "reflection":
            reflected.append(turn)
            page = turn["context"]
            return json.dumps(dict(contextId="busy", expectedRevision=page["revision"],
                events=[e["eventId"] for e in page["turns"]] + ["urgent"],
                level="condensed", summary="Skipped backlog", learning=[]))
        if turn["eventId"] == "urgent":
            discovery = dict(name="alert", version=1, payload=dict(finding="Urgent update"),
                definition=dict(name="alert", version=1, schema=dict(type="object",
                    properties=dict(finding=dict(type="string")), required=["finding"])))
            return json.dumps(dict(disposition="handled", reply="Noted", reflect="busy",
                                   learning=[discovery]))
        return "OK"

    with provider(state, respond=respond) as (config, _), host(state, True, configuration=config) as api:
        api("brain/setup", template="sequential", identity="Engineer", instructions="Inspect components.", model="check")
        for i in range(40):
            send(api, f"queued-{i}", "busy", "Routine")
        send(api, "urgent", "busy", "Critical change")
        turn, = reflected
        assert turn["context"]["more"]
        assert turn["current"] and turn["current"]["eventId"] == "urgent", turn["current"]
        assert not turn["current"]["checkpointEligible"]
        assert api("brain/contexts")[0]["pending"] == 41
        finding, = api("document/search", query="Urgent")["items"]
        assert finding["evidenceEvents"] == ["urgent"]


def opposing_results(state):
    observed = []

    def respond(turn):
        if turn.get("stage") == "attention":
            return "{}"
        if turn.get("stage") == "reflection":
            observed.extend(turn["comparison"]["experiences"])
            page = turn["context"]
            events = [entry["eventId"] for entry in page["turns"]]
            if turn.get("current"):
                events.append(turn["current"]["eventId"])
            return json.dumps(dict(contextId=page["id"], expectedRevision=page["revision"],
                                   events=events, level="condensed", summary="No change", learning=[]))
        if turn["eventId"] == "compare":
            return json.dumps(dict(disposition="handled", reply="Compared", reflect="build",
                                   compare="Build"))
        return "Failed" if turn["eventId"] == "first" else "Passed"

    with provider(state, respond=respond) as (config, _), host(state, True, configuration=config) as api:
        api("brain/setup", template="sequential", identity="Engineer", instructions="Inspect components.", model="check")
        for event in ("first", "second", "second"):
            send(api, event, "build", "Build now")
        send(api, "compare", "build", "Compare results")
        assert [e["reply"] for e in observed] == ["Passed", "Failed"], observed
        assert len({e["runId"] for e in observed}) == 2


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        opposing_results(Path(folder))
    with tempfile.TemporaryDirectory() as folder:
        backlog(Path(folder))
    with tempfile.TemporaryDirectory() as folder:
        compare(Path(folder))
    with tempfile.TemporaryDirectory() as folder:
        comparison_budget(Path(folder))
