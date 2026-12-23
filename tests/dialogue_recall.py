"""Exercise scoped historical search through the real Recall workflow and model adapter."""
import json
from pathlib import Path
import sqlite3
import tempfile

from brain import provider, wait
from callable_brain import call
from workflow_invocation import host, state_directory


def exercise(state):
    results = {}
    queries = {
        "words": dict(query="Orux memory second option"),
        "exact": dict(query="jade47", evidenceOrder="dialogue"),
        "context": dict(query="Orux"),
        "excluded": dict(query="private88"),
        "notes": dict(query="jade47", evidenceOrder="note"),
        "answer": dict(query="violet77"),
        "a": dict(query="routekey"),
        "b": dict(query="routekey"),
    }

    def chat(request):
        messages = request["messages"]
        turn = json.loads(next(m["content"] for m in messages if m["role"] == "user"))
        event = turn["eventId"]
        if messages[-1]["role"] == "tool":
            if event != "skip":
                raw = json.loads(messages[-1]["content"])
                results[event] = json.loads(raw["value"])
        elif event in queries:
            if event == "words":
                assert [t["eventId"] for t in turn["recent"]] == ["fill1", "fill2"]
            return call("recall", **queries[event])
        elif event == "skip":
            return call("attend", contextId="omit", objective="Test", retain=False)
        return dict(role="assistant", content="violet77" if event == "fill1" else "OK")

    def send(event, text="Check.", thread="developer"):
        api("brain/send", conversationId=thread, eventId=event, text=text)
        return wait(api, thread, event)

    with provider(state, chat=chat, window=32768) as (config, _):
        with host(state, True, configuration=config) as api:
            api("brain/setup", identity="Engineer", instructions="Help.", model="check",
                historyLimit=2, recallLimit=3)
            send("original", "Orux memory. The second option is ruby28.")
            send("update", "Correction. Replace the second option with jade47.")
            send("other", "private88 Orux memory jade47", "other")
            send("skip", "private88 Orux memory jade47")
            send("fill1", "Beax")
            send("fill2", "Relyx")
        # Simulate a stage 3 database with dialogue but no historical index.
        with sqlite3.connect(state_directory(state) / "orux.db") as db:
            db.executescript("DROP TRIGGER index_dialogue; DROP TABLE dialogue_search; "
                             "DROP VIEW dialogue_source;")
        with host(state, True, configuration=config) as api:
            receipt = send("words")
            print(results, flush=True)
            turns = results["words"]["dialogue"]
            assert [t["eventId"] for t in turns] == ["original", "update"]
            assert turns[0]["sequence"] < turns[1]["sequence"]
            assert {s["eventId"] for s in receipt["sources"]} == {"original", "update"}
            send("context")
            assert [t["matched"] for t in results["context"]["dialogue"]] == [True, False]
            send("exact")
            assert any(t["eventId"] == "update" and t["matched"] for t in results["exact"]["dialogue"])
            for event in ("excluded", "notes"):
                send(event)
                assert not results[event].get("dialogue"), results[event]
            send("answer")
            assert results["answer"]["dialogue"][0]["reply"] == "violet77"
            api("brain/focus", conversationId="developer", contextId="A", objective="One")
            send("seed", "routekey")
            send("a")
            assert results["a"]["dialogue"][0]["eventId"] == "seed"
            api("brain/focus", conversationId="developer", contextId="B", objective="Two")
            send("b")
            assert not results["b"].get("dialogue")


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        exercise(Path(folder))
