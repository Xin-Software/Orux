"""Exercise evidence review through the operator API and editable brain."""
import json
from pathlib import Path
import tempfile
import time

from brain import provider, wait
from commitments import delivered
from operator_memory import rejected
from workflow_invocation import host


def proposal(api, topic="build"):
    for _ in range(200):
        row = api("brain/beliefs", topic=topic)[0]
        if row["state"] != "pending":
            return row
        time.sleep(.05)
    raise AssertionError(row)


def exercise(state):
    def respond(turn):
        if turn.get("stage") == "attention":
            return "{}"
        if turn.get("stage") == "prediction":
            return json.dumps(dict(evaluation="unknown", explanation="Await verification."))
        if turn["source"] == "consolidation":
            if turn["message"] == "retry" and not any(
                json.loads(m[-1]["content"])["message"] == "retry" for m in messages[:-1]
            ):
                return json.dumps(dict(belief="Invalid", opposed=["invented"]))
            if len(turn["experiences"]) > 2:
                return json.dumps(dict(belief="Cache is optional", opposed=["warm"]))
            return json.dumps(dict(belief="Build needs a cache", opposed=["cold"]))
        return "Recorded"

    with provider(state, respond=respond) as (config, messages), host(state, True, configuration=config) as api:
        api("brain/setup", template="sequential", identity="Atlas", instructions="Compare builds.", model="check")
        api("brain/limits", contexts=1, detailBytes=8192)
        for event in ("warm", "cold"):
            api("brain/send", eventId=event, conversationId=event, text="build " + event + ("x" * 2200 if event == "warm" else ""))
            wait(api, event, event)
        rejected("invalid_evidence", api, "brain/consolidate", topic="build", events=["warm", "warm"])
        api("brain/consolidate", topic="build", events=["warm", "cold"])
        row = proposal(api)
        assert row["state"] == "candidate" and row["opposed"] == ["cold"], row
        assert row["belief"] == "Build needs a cache"
        turn = json.loads(messages[-1][-1]["content"])
        assert {e["event"] for e in turn["experiences"]} == {"warm", "cold"}
        assert turn["experiences"][0]["excerpt"].count("Recorded") == 1
        assert all("build warm" not in m["content"] for m in messages[-1] if m["role"] == "system")

        def recall(event):
            api("brain/send", eventId=event, conversationId="query", text="build")
            wait(api, "query", event)
            return json.loads(messages[-1][-1]["content"])["beliefs"]

        assert not recall("before")
        rejected("belief_pending", api, "brain/consolidate", topic="build", events=["cold", "warm"])
        api("brain/review-belief", topic="build", id=row["id"], decision="approve")
        assert recall("after")[0]["belief"] == row["belief"]
        assert wait(api, "query", "after")["sources"] == [
            dict(runId=row["run"], revision=1, beliefId=row["id"])]
        rejected("no_new_evidence", api, "brain/consolidate", topic="build", events=["cold", "warm"])
        rejected("no_new_evidence", api, "brain/consolidate", topic="Build", events=["warm", "cold"])
        prediction = dict(objective="Verify build", criteria="Tests pass", eventId="clean",
                          prediction="Tests fail without cache", confidence=95,
                          reviewAt="2099-01-01T00:00:00Z")
        api("brain/promise", id="warm", promise=prediction)
        api("brain/send", eventId="clean", conversationId="ci", text="Tests passed without cache")
        wait(api, "ci", "clean")
        delivered(api, "warm")
        api("brain/evaluate", id="warm", outcome="contradicted")
        api("brain/consolidate", topic="build", events=["cold", "warm", "clean"])
        correction = proposal(api)
        original = json.loads(messages[-1][-1]["content"])["experiences"][0]
        assert original["prediction"] == prediction["prediction"]
        assert original["evaluation"] == "contradicted" and original["confidence"] == 95
        assert "Tests passed" in original["observation"]
        api("brain/review-belief", topic="build", id=correction["id"], decision="approve")
        current, previous = api("brain/beliefs", topic="build")
        assert previous["state"] == "superseded" and previous["opposed"] == ["cold"]
        assert current["state"] == "approved" and current["opposed"] == ["warm"]
        assert [b["belief"] for b in recall("again")] == ["Cache is optional"]

        rejected("belief_changed", api, "brain/review-belief", topic="build",
                 id=row["id"], decision="approve")
        api("brain/consolidate", topic="retry", events=["warm", "cold"])
        assert proposal(api, "retry")["state"] == "failed"
        api("brain/consolidate", topic="retry", events=["warm", "cold"])
        retry = proposal(api, "retry")
        assert retry["state"] == "candidate"
        api("brain/review-belief", topic="retry", id=retry["id"], decision="reject")
        assert proposal(api, "retry")["state"] == "rejected"


    import sqlite3
    from workflow_invocation import state_directory

    with sqlite3.connect(state_directory(state) / "orux.db") as db:
        db.execute("UPDATE brain_beliefs SET topic='Build',decision='approved' "
                   "WHERE topic='build' AND decision='superseded'")
    with host(state, True) as api:
        latest, older = api("brain/beliefs", topic="BUILD")
        assert latest["state"] == "approved" and older["state"] == "superseded"


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        exercise(Path(folder))
