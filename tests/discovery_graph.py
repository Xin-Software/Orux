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
        "again": [("change", "extra", "related", "supports")],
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
            answer = call("relate", newer=newer, older=older, previous=previous, kind=kind,
                          expectedRevision=revision, evidence=[older, newer], confidence=72,
                          basis="The verification applies to this release.")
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
            for event, count in [("again", 7), ("last", 8)]:
                send(api, event, "team", "Correction. Atlas release uses red.")
                until(lambda: len(results) >= count)
            until(lambda: all(q["state"] == "done" for q in api("brain/discovery")["items"]))
        assert "foreign" not in json.dumps(views)
        reviews = [r for r in views[-1]["history"] if r["older"] == "extra"]
        assert [r["revision"] for r in reviews] == [2, 1], reviews
        assert reviews[0]["confidence"] == 72 and reviews[0]["evidence"] == ["change", "extra"]
        assert [r.get("error") for r in results[:3]] == [
            "invalid_relationship", "operator_relationship", "relationship_conflict"], results
        assert [r["replay"] for r in results[3:]] == [False, True, False, False, False]
        with host(root, True, configuration=config) as api:
            assert api("brain/discovery")["configured"]
        with sqlite3.connect(state_directory(root) / "orux.db") as db:
            assert db.execute("SELECT previous,kind FROM relationship_changes ORDER BY rowid").fetchall() == [
                ("supersedes", "contradicts"), ("none", "related"),
                ("related", "supports"), ("supports", "none")]
            assert db.execute("SELECT kind FROM exchange_links WHERE active AND origin='discovery'").fetchall() == [
                ("contradicts",)]


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        exercise(Path(folder))
