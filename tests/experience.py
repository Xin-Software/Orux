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
            sources = [r["eventId"] for r in comparison["experiences"] if "test #" in r["message"]]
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
        api("brain/setup", identity="Engineer", instructions="Inspect components.", model="check")
        send(api, "north", "north", "Zephyr test #1 required copper")
        send(api, "duplicate", "other", "Zephyr test #1 required copper")
        send(api, "south", "south", "Zephyr test #2 required copper")
        send(api, "done", "south", "Done with the second inspection")
        assert evidence and "comparison" in evidence[0], evidence
        original = evidence[0]["comparison"]["experiences"]
        assert [x["eventId"] for x in original].count("north") == 1
        assert "duplicate" not in [x["eventId"] for x in original]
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
        api("brain/setup", identity="Engineer", instructions="Compare observations.", model="check")
        send(api, "small", "west", "Baseline")
        send(api, "large", "west", "Detailed measurement")
        results = api("document/search", query="Zephyr", personal=True)["items"]
        assert len(results) == 2 and len(results[0]["payload"]["result"]) > 8192
        send(api, "new", "east", "Check a new measurement")
        assert [d["payload"]["result"] for d in compared] == ["Zephyr baseline"]


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        compare(Path(folder))
    with tempfile.TemporaryDirectory() as folder:
        comparison_budget(Path(folder))
