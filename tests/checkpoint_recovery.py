"""Restart Orux at the first compacted request with an open publication review."""
from contextlib import closing
import json
import os
from pathlib import Path
import pwd
import sqlite3
import tempfile
from threading import Event

from brain import provider, wait
from callable_brain import call
from commitments import send
from workflow_invocation import host, state_directory


def exercise(root, profile="host"):
    work = root / "work"
    work.mkdir()
    dbpath = state_directory(root) / "orux.db"
    started, resume = Event(), Event()
    views, results = {}, {}
    publications = []

    def chat(request):
        messages = request["messages"]
        turn = json.loads(next(m["content"] for m in messages if m["role"] == "user"))
        event = turn["eventId"]
        views[event] = turn
        if messages[-1]["role"] == "tool":
            if event in ("note", "stale", "race", "correct"):
                results[event] = json.loads(json.loads(messages[-1]["content"])["value"])
        elif event == "publish" and profile == "none":
            publications.append(event)
        elif event == "publish":
            return call("shell", command="printf 'published\\n' >> effects")
        elif event == "learn":
            return call("remember", finding="Review every publication", scope="Atlas",
                        uncertainty="current policy")
        elif event == "note":
            return call("attend", checkpoint="Review amber", expectedRevision=0)
        elif event == "interrupt" and not resume.is_set():
            started.set()
            resume.wait(20)
        elif event in ("correct", "race", "stale"):
            revision = views["interrupt"]["workingState"]["revision"]
            if event == "race":
                revision = turn["workingState"]["revision"]
            return call("attend", expectedRevision=revision,
                        checkpoint="Review cobalt" if event == "correct" else "Review amber")
        return dict(role="assistant", content="Recorded")

    def assert_once():
        if profile == "none":
            assert publications == ["publish"]
        else:
            assert (work / "effects").read_text().splitlines() == ["published"]

    def service(config):
        if profile == "none":
            return host(root, True, configuration=config)
        return host(root, True, configuration=dict(config, Brain__HostDirectory=str(work),
                    Brain__HostAccount=pwd.getpwuid(os.getuid()).pw_name))

    def receipts():
        with closing(sqlite3.connect(dbpath)) as db:
            return db.execute("SELECT * FROM learning_receipts WHERE activation='learn'").fetchall()

    with provider(root, chat=chat, window=32768) as (config, _):
        try:
            with service(config) as api:
                api("brain/setup", identity="Engineer", instructions="Review releases.", model="check",
                    profile=profile, historyLimit=2)
                version = api("brain/status")["version"]
                first = send(api, "publish", "Publish once.")
                api("brain/promise", id="publish", promise=dict(objective="Review deployment",
                    criteria="Check release", reviewAt="2099-01-01T00:00:00Z"))
                send(api, "learn", "Remember the review policy.")
                send(api, "note", "Review amber.")
                assert results["note"]["staged"]
                for index in range(3):
                    send(api, f"other{index}", f"Discuss build {index}")
                saved = receipts()
                assert len(saved) == 1, saved
                api("brain/send", conversationId="original", eventId="interrupt", text="Review status?")
                assert started.wait(10)
                assert views["interrupt"]["conversationBlocks"][0]["end"] == 4
        finally:
            resume.set()

        # The simulator has no cache. Restart Orux with the same pinned profile.
        with service(config) as api:
            stopped = wait(api, "original", "interrupt", "uncertain")
            assert not api("brain/status")["enabled"]
            # Simulate the operator reviewing the exact blocker before releasing the session.
            run = stopped["runId"]
            session = api("run/get", runId=run)["sessionId"]
            assert api("session/get", sessionId=session)["blockingRunId"] == run
            assert_once()
            assert receipts() == saved
            api("session/continue", sessionId=session, runId=run)
            restored = api("brain/restore", target="current")
            assert restored["enabled"] and restored["version"] == version
            send(api, "correct", "Correction. Review cobalt.")
            assert results["correct"]["staged"], results
            assert views["correct"]["outstanding"]["promises"][0]["id"] == "publish"
            interrupted, = (entry for entry in api("brain/history", conversationId="original")
                            if entry["eventId"] == "interrupt")
            assert interrupted["state"] == "uncertain", interrupted
            send(api, "stale", "Attempt obsolete update.")
            assert not results["stale"]["staged"] and results["stale"]["conflict"]
        with service(config) as api:
            send(api, "check", "Resume review.")
            assert views["check"]["workingState"]["text"] == "Review cobalt"
            # Commit a newer note for the preceding turn between staging and settlement.
            with closing(sqlite3.connect(dbpath)) as db:
                db.executescript("""
                    CREATE TRIGGER concurrent_note AFTER INSERT ON work_drafts BEGIN
                        INSERT INTO work_checkpoints SELECT seq,thread,route,'Verified cobalt'
                        FROM dialogue_turns WHERE event='check';
                    END;
                """)
            send(api, "race", "Review while another note settles.")
            assert results["race"]["staged"]
            send(api, "final", "Read latest review.")
            assert views["final"]["workingState"]["text"] == "Verified cobalt"
            assert api("brain/promises", id="publish")[0]["state"] == "open"
            assert send(api, "publish", "Publish once.")["runId"] == first["runId"]
            assert send(api, "learn", "Remember the review policy.")["eventId"] == "learn"
            assert_once()
            assert receipts() == saved
            with closing(sqlite3.connect(dbpath)) as db:
                assert db.execute("SELECT count(*) FROM work_drafts").fetchone() == (0,)
                events = [row[0] for row in db.execute("SELECT event FROM dialogue_turns ORDER BY seq")]
                assert events[:6] == ["publish", "learn", "note", "other0", "other1", "other2"]
                assert len(events) == 11, events
                assert events[-5:] == ["correct", "stale", "check", "race", "final"], events
    print(f"Compacted {profile} restart, stale checkpoint, obligation and receipts passed")


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        exercise(Path(folder), "none")
    with tempfile.TemporaryDirectory() as folder:
        exercise(Path(folder))
