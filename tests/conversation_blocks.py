"""Inspect the actual operator and Discovery projections across restarts."""
import json
from pathlib import Path
import sqlite3
import tempfile

from brain import provider, wait
from callable_brain import call
from discovery import until
from workflow_invocation import host, state_directory


def exercise(root):
    views, answers, offers = {}, {}, []

    def chat(request):
        messages = request["messages"]
        turn = json.loads(next(m["content"] for m in messages if m["role"] == "user"))
        if turn.get("stage") == "discovery":
            offers.append((turn["origin"], (turn.get("graph") or {}).get("block")))
            return dict(role="assistant", content="Done")
        event = turn["eventId"]
        views[event] = turn
        if messages[-1]["role"] == "tool":
            answers[event] = json.loads(json.loads(messages[-1]["content"])["value"])
        elif event == "omit":
            return call("attend", contextId="omit", objective="Test", retain=False)
        elif event == "resume":
            return call("recall", query="event:t2", evidenceOrder="dialogue")
        elif event == "after":
            return call("attend", checkpoint="Stale note",
                        expectedRevision=views["clear"]["workingState"]["revision"])
        elif event == "ignored":
            return call("attend", checkpoint="Discard this draft.",
                        expectedRevision=turn["workingState"]["revision"])
        elif event in ("t0", "clear", "large"):
            note = {"t0": "Decision A. Verify B next.", "clear": "", "large": "x" * 2049}
            return call("attend", checkpoint=note[event],
                        expectedRevision=turn.get("workingState", {}).get("revision", 0))
        if event == "ignored":
            return dict(role="assistant", content=json.dumps(dict(disposition="ignored", reason="Test")))
        return dict(role="assistant", content="OK")

    def send(event, thread="team"):
        text = event + (" " + "long " * 80 + "originalTail" if event == "t2" else "")
        api("brain/send", conversationId=thread, eventId=event, text=text)
        return wait(api, thread, event)["runId"]

    with provider(root, chat=chat, window=32768) as (config, _):
        path = Path(config["ORUX_MODEL_PROFILES"])
        profile, = json.loads(path.read_text())
        profile.update(Sections=dict(preferredTokens=8192), ContextTokens=32768, OutputCap=768)
        path.write_text(json.dumps([profile]))
        with host(root, True, configuration=config) as api:
            api("brain/setup", identity="Developer", instructions="Help.", model="check", historyLimit=2)
            api("brain/discovery-install", intake="automatic", hourly=96)
            send("t0")
            assert answers["t0"]["staged"], answers
            send("foreign", "other")
            send("omit")
            for i in range(1, 14):
                send("t" + str(i))
            assert "conversationBlocks" not in views["t5"]
            assert len(views["t6"]["conversationBlocks"]) == 1
            assert "originalTail" not in json.dumps(views["t6"]["conversationBlocks"])
            api("brain/discovery-control", action="resume")
            until(lambda: len([block for _, block in offers if block]) == 3)
            api("brain/discovery-control", action="pause")
            assert {origin for origin, block in offers if block} == {"t3", "t7", "t11"}
        dbpath = state_directory(root) / "orux.db"
        with sqlite3.connect(dbpath) as db:
            assert db.execute("SELECT count(*) FROM work_drafts").fetchone() == (0,)
            assert db.execute("SELECT count(*) FROM dialogue_positions").fetchone() == (15,)
            # Simulate the previous draft schema while preserving the settled note.
            db.execute("ALTER TABLE work_drafts DROP COLUMN expected")
            db.execute("ALTER TABLE work_drafts DROP COLUMN route")
        with host(root, True, configuration=config) as api:
            run = send("resume")
            # Subject inference precedes the first reasoning request.
            subject, row, *_ = api("execution/models", executionId=run)["items"]
            assert subject["sections"] is None
            assert row["sections"]["sources"]["turnCount"] == 2, row["sections"]
            view = views["resume"]
            blocks = view["conversationBlocks"]
            assert [(b["start"], b["end"]) for b in blocks] == [(1, 8), (9, 12)], blocks
            assert [s["eventId"] for s in blocks[0]["sources"]] == ["t0", "t3", "t4", "t7"]
            assert [t["eventId"] for t in view["recent"]] == ["t12", "t13"]
            assert "foreign" not in json.dumps(blocks) and "omit" not in json.dumps(blocks)
            assert view["workingState"]["text"] == "Decision A. Verify B next."
            assert answers["resume"]["dialogue"][0]["message"].endswith("originalTail")
            api("brain/send", conversationId="team", eventId="ignored", text="Ignore this")
            wait(api, "team", "ignored", "ignored")
            send("large")
            assert "checkpoint_too_long" in str(answers["large"])
            send("clear")
            assert views["clear"]["workingState"] == view["workingState"]
            send("after")
            assert answers["after"] == {"staged": False, "conflict": True}
            cleared = views["after"]["workingState"]
            assert set(cleared) == {"revision"} and cleared["revision"] > view["workingState"]["revision"]
            api("brain/focus", conversationId="team", contextId="route", objective="Test")
            send("route")
            for event in ("foreign", "route"):
                assert not {"conversationBlocks", "workingState", "recent"}.intersection(views[event])
        profile.update(Sections=dict(preferredTokens=1))
        path.write_text(json.dumps([profile]))
        with host(root, True, configuration=config) as api:
            # The explicit route has its own history, even under a tiny preference.
            for i in range(6):
                run = send("pressure" + str(i))
            _, row = api("execution/models", executionId=run)["items"]
            sources = row["sections"]["sources"]
            assert "conversationBlocks" in sources["releasedFields"], sources
            assert sources["turnCount"] == 1 and sources["firstTurn"] == 1, sources
            assert [t["eventId"] for t in views["pressure5"]["recent"]] == ["pressure4"]
        # Simulate an older database, without any stored positions or checkpoints.
        with sqlite3.connect(dbpath) as db:
            db.executescript("DROP TRIGGER position_dialogue; DROP TRIGGER abandon_draft;"
                             "DROP TABLE dialogue_positions; DROP TABLE work_drafts;"
                             "DROP TABLE work_checkpoints;")
        with host(root, True, configuration=config):
            with sqlite3.connect(dbpath) as db:
                assert db.execute("SELECT count(*) FROM dialogue_positions").fetchone() == (26,)
        print("Conversation blocks, original evidence, Discovery, checkpoints and upgrade passed")


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        exercise(Path(folder))
