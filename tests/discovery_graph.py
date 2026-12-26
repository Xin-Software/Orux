"""Exercise Relate through a published Discovery workflow without live inference."""
import json
from pathlib import Path
import sqlite3
import tempfile

from brain import provider
from callable_brain import call
from cognition import send
from discovery import until
from workflow_invocation import host, state_directory


def exercise(root):
    # The second and third opportunities reconsider a pair from the first.
    operations = {
        "change": [("change", "foreign", "none", "supports"),
                   ("change", "locked", "none", "related"),
                   ("change", "base", "none", "related"),
                   ("change", "base", "supersedes", "contradicts"),
                   ("change", "base", "supersedes", "contradicts"),
                   ("change", "extra", "none", "related")],
        "again": [("change", "extra", "related", "supports")] * 4,
        "last": [("change", "extra", "supports", "none")],
    }
    results = []
    views = []

    def chat(request):
        messages = request["messages"]
        turn = json.loads(next(m["content"] for m in messages if m["role"] == "user"))
        if turn.get("stage") != "discovery":
            return dict(role="assistant", content="OK")
        if messages[-1]["role"] == "tool":
            results.append(json.loads(json.loads(messages[-1]["content"])["value"]))
        else:
            views.append(turn.get("graph", {}))
        pending = operations.get(turn["origin"], [])
        if pending:
            newer, older, previous, kind = pending.pop(0)
            revision = {"change": 0, "again": 1, "last": 2}[turn["origin"]]
            details = dict(expectedRevision=revision, evidence=[older, newer], confidence=72,
                           basis="The verification applies to this release.")
            if turn["origin"] == "again":
                details.update([dict(confidence=91), dict(evidence=[older, newer, "base"]),
                                dict(expectedRevision=0), dict(evidence=["foreign"])][len(pending)])
            answer = call("relate", newer=newer, older=older, previous=previous, kind=kind, **details)
            answer["tool_calls"][0]["id"] += str(len(results))
            return answer
        return dict(role="assistant", content="Done")

    with provider(root, chat=chat, window=32768) as (config, _):
        with host(root, True, configuration=config) as api:
            api("brain/setup", model="check", identity="Developer", instructions="Help.", historyLimit=8)
            api("brain/discovery-install", intake="automatic")
            send(api, "foreign", "outside", "Atlas release private.")
            send(api, "locked", "team", "Red.")
            send(api, "extra", "team", "Verification succeeded.")
            send(api, "base", "team", "Atlas release uses amber.")
            send(api, "change", "team", "Correction. Atlas release uses blue.")
            api("brain/associate", newer="change", older="locked", kind="related", active=False)
            api("brain/discovery-control", action="resume")
            until(lambda: len(results) >= 6)
            for event, count in [("again", 10), ("last", 11)]:
                send(api, event, "team", "Correction. Atlas release uses red.")
                until(lambda: len(results) >= count)
            until(lambda: all(q["state"] == "done" for q in api("brain/discovery")["items"]))
        assert "foreign" not in json.dumps(views)
        reviews = [r for r in views[-1]["history"] if r["older"] == "extra"]
        assert [r["revision"] for r in reviews] == [2, 1], reviews
        assert reviews[0]["confidence"] == 72 and reviews[0]["evidence"] == ["base", "change", "extra"]
        assert [r.get("error") for r in results[:3]] == [
            "invalid_relationship", "operator_relationship", "relationship_conflict"], results
        assert [r["replay"] for r in results[3:6]] == [False, True, False]
        assert results[6]["error"] == "invalid_relationship_evidence"
        assert results[7]["error"] == results[9]["error"] == "relationship_conflict"
        assert results[8]["revision"] == 2 and results[10]["revision"] == 3
        with host(root, True, configuration=config) as api:
            pair = dict(newer="change", older="extra")
            history = api("brain/relationship-history", **pair)
            assert [r["revision"] for r in history] == [3, 2, 1], history
            assert history[0]["kind"] == "none" and history[1]["confidence"] == 72
            assert api("brain/relationship-history", before=2, **pair) == history[2:]
            assert not api("brain/relationship-history", newer="change", older="foreign")
        with sqlite3.connect(state_directory(root) / "orux.db") as db:
            assert db.execute("SELECT previous,kind FROM relationship_changes ORDER BY rowid").fetchall() == [
                ("supersedes", "contradicts"), ("none", "related"),
                ("related", "supports"), ("supports", "none")]
            assert db.execute("SELECT kind FROM exchange_links WHERE active AND origin='discovery'").fetchall() == [
                ("contradicts",)]
            db.execute("INSERT INTO dialogue_exclusions VALUES('base')")
        with host(root, True, configuration=config) as api:
            history = api("brain/relationship-history", **pair)
            assert history[0]["confidence"] == 72
            assert not any(history[1].get(k) for k in ["confidence", "basis", "evidence"]), history
            assert not api("brain/relationship-history", newer="change", older="base")
        # Rebuild a pre-assessment store. Preserve withdrawals without inventing judgements.
        with sqlite3.connect(state_directory(root) / "orux.db") as db:
            db.executescript("DROP TRIGGER record_relationship; DROP TABLE relationship_reviews;")
        with host(root, True, configuration=config) as api:
            history = api("brain/relationship-history", **pair)
            assert [r["revision"] for r in history] == [3, 2, 1]
            assert all(r.get("confidence") is None for r in history)


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        exercise(Path(folder))
