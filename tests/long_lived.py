"""Exercise the production Host and SQLite store across four simulated weeks on Linux."""
from contextlib import closing
from datetime import datetime, timedelta, timezone
import json
from pathlib import Path
import pwd
import os
import sqlite3
import tempfile

from brain import provider, wait
from callable_brain import call
from commitments import delivered, send
from subject_stage import activate_control
from weekly import configure
from workflow_invocation import host, publish, state_directory


def interrupt(root, config):
    # Reset only the derived projection in this disposable store. Abort after link insertion.
    path = state_directory(root) / "orux.db"
    with closing(sqlite3.connect(path)) as db:
        db.executescript("""
            DELETE FROM exchange_links WHERE origin='inferred';
            UPDATE graph_cursor SET seq=0;
            CREATE TRIGGER stop_projection BEFORE UPDATE ON graph_cursor WHEN NEW.seq>0
            BEGIN SELECT RAISE(ABORT,'interrupted_projection'); END;
        """)
    try:
        with host(root, True, configuration=config):
            raise AssertionError("Projection fault was not reached")
    except RuntimeError:
        assert "interrupted_projection" in (root / "service.log").read_text()
    with closing(sqlite3.connect(path)) as db:
        assert db.execute("SELECT seq FROM graph_cursor").fetchone() == (0,)
        assert not db.execute("SELECT 1 FROM exchange_links WHERE origin='inferred'").fetchall()
        db.execute("DROP TRIGGER stop_projection")
        db.commit()


def exercise(root, edited, library):
    work = root / "work"
    work.mkdir()
    effect = work / "published"
    requests = {}
    marker = "private-iris-729"
    deadline = datetime.now(timezone.utc) + timedelta(days=16)

    def chat(request):
        messages = request["messages"]
        turn = json.loads(next(m["content"] for m in messages if m["role"] == "user"))
        event = turn["eventId"]
        requests[event] = turn
        if not event.startswith("iris"):
            assert marker not in json.dumps(messages)
        if event == "publish" and messages[-1]["role"] != "tool":
            return call("shell", command="printf 'confirmed\\n' >> published")
        return dict(role="assistant", content="Recorded")

    with provider(root, chat=chat, window=32768) as (config, calls):
        config = configure(root, config, 2000000)
        config.update(LD_PRELOAD=library, FAKETIME_DONT_FAKE_MONOTONIC="1",
                      Brain__HostAccount=pwd.getpwuid(os.getuid()).pw_name,
                      Brain__HostDirectory=str(work))
        def week(number):
            return host(root, True, configuration=dict(config, FAKETIME=f"+{7 * number}d"))

        with week(0) as api:
            api("brain/setup", identity="Engineer", instructions="Review releases.", model="check",
                profile="host", historyLimit=4)
            if edited:
                activate_control(api, False)
                draft = api("workflow/manage/get", id="orux-brain")["draft"]
                draft["design"]["title"] = "Edited reviewer"
                pin = publish(api, draft["design"], draft["revision"])["basis"]
                api("brain/activate", workflow="orux-brain", version=pin)
            original = api("brain/status")["version"]
            first = send(api, "publish", "Publish once.", "atlas")
            assert effect.read_text().splitlines() == ["confirmed"]
            api("brain/promise", id="publish", promise=dict(objective="Review deployment",
                criteria="Check release", reviewAt=deadline.strftime("%Y-%m-%dT%H:%M:%SZ")))
            send(api, "old", "Atlas release colour is amber.", "atlas")
            send(api, "iris0", marker, "iris")
            send(api, "new", "Correction. Atlas release colour is cobalt.", "atlas")
            api("brain/associate", newer="new", older="old", kind="related", active=True)
            assert api("brain/budget")["usedTokens"] > 0
        if edited:
            interrupt(root, dict(config, FAKETIME="+7d"))
        for number in range(1, 5):
            with week(number) as api:
                if number <= 2:
                    assert api("brain/promises", id="publish")[0]["state"] == "open"
                    assert api("brain/budget")["usedTokens"] == 0
                if number == 1:
                    assert api("brain/status")["version"] == original
                    if edited:
                        draft = api("workflow/manage/get", id="orux-brain")["draft"]
                        assert draft["design"]["title"] == "Edited reviewer"
                        design = api("brain/template")
                        design["title"] = draft["design"]["title"]
                        new = publish(api, design, draft["revision"])["basis"]
                        api("brain/activate", workflow="orux-brain", version=new)
                if number == 2 and edited:
                    assert api("brain/status")["version"] == new
                    api("brain/restore", target="previous")
                    assert api("brain/status")["version"] == original
                if number == 3:
                    receipt = delivered(api, "publish")
                    delivery = receipt["delivery"]
                    wait(api, "atlas", delivery)
                if number == 4:
                    assert delivered(api, "publish")["delivery"] == delivery
                    assert sum(i["eventId"] == delivery for i in api("brain/history", conversationId="atlas")) == 1
                    assert all(i["eventId"] != delivery for i in api("brain/history", conversationId="iris"))
                retry = send(api, "publish", "Publish once.", "atlas")
                assert retry["runId"] == first["runId"]
                assert effect.read_text().splitlines() == ["confirmed"]
                for index in range(3):
                    send(api, f"iris{number}-{index}", marker + f" report {number}-{index}", "iris")
                    send(api, f"atlas{number}-{index}", f"Discuss build {number}-{index}", "atlas")
                assert requests[f"atlas{number}-2"].get("subjectHint") == (
                    None if edited and number >= 2 else "Synthetic subject")
        with closing(sqlite3.connect(state_directory(root) / "orux.db")) as db:
            assert db.execute("PRAGMA integrity_check").fetchone() == ("ok",)
            links = db.execute("""SELECT origin,kind FROM exchange_links l
                JOIN dialogue_turns n ON n.seq=l.newer JOIN dialogue_turns o ON o.seq=l.older
                WHERE n.event='new' AND o.event='old' AND active""").fetchall()
            assert ("operator", "related") in links, links
            assert db.execute("SELECT seq FROM graph_cursor").fetchone() == db.execute(
                "SELECT max(seq) FROM dialogue_turns").fetchone()
        print("WEEKS", dict(edited=edited, days=28, calls=len(calls), effects=1, deliveries=1), flush=True)


if __name__ == "__main__":
    library, = Path("/usr/lib").glob("*/faketime/libfaketime.so.1")
    for edited in (False, True):
        with tempfile.TemporaryDirectory() as folder:
            exercise(Path(folder), edited, str(library))
