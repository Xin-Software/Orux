"""Exercise learning receipts and designer-controlled evidence across real activations."""
from datetime import datetime, timedelta, timezone
import json
from pathlib import Path
import tempfile
import time

from cognition import send, wait
from workflow_invocation import host, publish, typed_graph, row, route, ret


def record(key, target, method, request, **config):
    return dict(row(key, "Agent records", "", [route("done", "Done", target)]),
                configuration=dict(method=method, **config),
                value=dict(kind="literal", value=json.dumps(request)))


def activate(api, name, rows):
    version = publish(api, typed_graph(name, rows))["basis"]
    api("brain/activate", workflow=name, version=version)


def recovery(state, discover=False, conflict=False):
    with host(state, True) as api:
        api("brain/setup", template="sequential", identity="Atlas", instructions="Observe", model="default")
        events = ["a", "b", "c", "d"]
        for event in events:
            send(api, event, "core", "Observation " + event)
        before, = api("brain/contexts")
        definition = dict(name="fault", version=1, schema=dict(type="object",
            properties={"signal": dict(type="string")}, required=["signal"]))
        edit = dict(name="fault", version=1, definition=definition, payload=dict(signal="Anomaly"))
        change = dict(contextId="core", expectedRevision=before["revision"], level="condensed",
                      summary="Checked", events=events, learning=[edit] if discover else [])
        wake = datetime.now(timezone.utc) + timedelta(seconds=3)
        defer = dict(disposition="deferred", wake=wake.isoformat(), reason="Retry after restart")
        activate(api, "first", [record("write", "end", "replace", change),
            dict(ret("end", "ports.write.done"), value=dict(kind="literal", value=json.dumps(defer)))])
        api("brain/send", eventId="check", conversationId="other", text="Check")
        wait(api, "other", "check", "deferred")
        after, = api("brain/contexts")
        assert after["revision"] == before["revision"] + 1 and after["pending"] == 0
        if discover:
            item, = api("document/search", query="Anomaly")["items"]
            api("document/forget", id=item["id"], expectedRevision=1)
        if conflict:
            change["summary"] = "Altered"
        activate(api, "retry", [record("write", "end", "replace", change),
                                ret("end", "ports.write.done")])
    with host(state, True) as api:
        for _ in range(150):
            if api("brain/history", conversationId="other")[0]["state"] != "deferred":
                break
            time.sleep(.05)
        result = wait(api, "other", "check", "failed" if conflict else "handled")
        if not conflict:
            assert json.loads(result["reply"]) == []
        assert api("brain/contexts") == [after]
        assert not api("document/search", query="Anomaly")["items"]
        api("brain/send", eventId="stale", conversationId="other", text="New operation")
        wait(api, "other", "stale", "failed")
        assert api("brain/contexts") == [after]


if __name__ == "__main__":
    for discover, conflict in [(False, False), (True, False), (False, True)]:
        with tempfile.TemporaryDirectory() as folder:
            recovery(Path(folder), discover, conflict)


def strategy(state):
    from brain import provider

    decisions = []

    def respond(request):
        if request.get("stage") == "attention":
            return "{}"
        decisions.append(request)
        return "Considered"

    with provider(state, respond=respond) as (config, _):
        config.update(ORUX_EMBEDDING_MODEL="offline", ORUX_EMBEDDING_PORT="1")
        with host(state, True, configuration=config) as api:
            api("brain/setup", template="sequential", identity="Atlas", instructions="Compare", model="check", recallLimit=2)
            for event in ("source", "note", "extra"):
                api("brain/send", eventId=event, conversationId="seed", text="compiler " + event,
                    remember=True)
                note = wait(api, "seed", event)
                if event == "source":
                    run = note["runId"]
            api("document/define", name="report", version=1, schema=dict(type="object",
                properties={"body": dict(type="string")}, required=["body"]))
            def save(text):
                return api("document/save", name="report", runId=run, version=1,
                           expectedRevision=0, personal=True, payload={"body": text})
            old = save("compiler crash")
            save("unrelated")
            query = "compiler"
            send(api, "balanced", "work", query)
            first = decisions[-1]
            assert [d["id"] for d in first["documents"]] == [old["id"]], first
            assert len(first["memories"]) == 1 and not first["semanticComplete"]
            assert [e["category"] for e in first["ranking"]] == ["document", "note"]
            assert first["ranking"][0]["source"]["documentId"] == old["id"]
            draft = api("workflow/manage/get", id="orux-brain")["draft"]
            design = draft["design"]
            recall = next(r for r in design["rows"] if r["id"] == "recall")
            recall["configuration"]["evidenceOrder"] = "note"
            version = publish(api, design, draft["revision"])["basis"]
            api("brain/activate", workflow="orux-brain", version=version)
            send(api, "notes", "work", query)
            assert len(decisions[-1]["memories"]) == 2 and not decisions[-1]["documents"]
            api("brain/restore", target="default")
            send(api, "shared", "work", run)
            same = decisions[-1]
            assert same["documents"][0]["source"] == same["memories"][0]["source"] == run
            activate(api, "candidate", [
                record("fetch", "done", "candidates", dict(query=query)),
                ret("done", "ports.fetch.done")])
            reply = send(api, "available", "work", query)["reply"]
            pool = json.loads(reply)
            assert not pool["semanticComplete"]
            assert {(c["category"], c["rank"]) for c in pool["items"]} == {
                ("note", 1), ("note", 2), ("document", 1)}
            document, = [c for c in pool["items"] if c["category"] == "document"]
            assert document["source"]["documentId"] == old["id"]
            assert document["content"]["payload"] == old["payload"]


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        strategy(Path(folder))


def independent_saves(state):
    with host(state, True) as api:
        api("brain/setup", template="sequential", identity="Atlas", instructions="Observe", model="default")
        definition = dict(name="trial", version=1, schema=dict(type="object",
            properties={"result": dict(type="string")}, required=["result"]))
        edit = dict(name="trial", version=1, payload=dict(result="baseline"))
        first = dict(operationId="one", learning=[dict(edit, definition=definition)])
        second = dict(operationId="two", learning=[edit])
        third = dict(operationId="three", learning=[edit])
        activate(api, "trials", [
            record("create", "add", "save", first),
            record("add", "repeat", "save", second),
            record("repeat", "another", "save", second),
            record("another", "done", "save", third),
            ret("done", "ports.another.done")])
        send(api, "trial", "core", "Repeat")
        assert len(api("document/search", query="baseline")["items"]) == 3
        changed = dict(operationId="two", learning=[dict(edit, payload=dict(result="changed"))])
        activate(api, "conflict", [
            record("add", "repeat", "save", second),
            record("repeat", "done", "save", changed),
            ret("done", "ports.repeat.done")])
        api("brain/send", eventId="conflict", conversationId="core", text="Conflict")
        wait(api, "core", "conflict", "failed")
        assert len(api("document/search", query="baseline")["items"]) == 4
        assert not api("document/search", query="changed")["items"]


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        independent_saves(Path(folder))


def interrupted_write(state, unsettled=False):
    """Abort the last discovery write after staging the checkpoint and receipt."""
    import sqlite3
    from workflow_invocation import state_directory

    with host(state, True) as api:
        api("brain/setup", template="sequential", identity="Atlas", instructions="Observe", model="default")
        send(api, "a", "core", "Look into problem")
        before, = api("brain/contexts")
        definition = dict(name="fault", version=1, schema=dict(type="object",
            properties={"signal": dict(type="string")}, required=["signal"]))
        discovery = dict(name="fault", version=1, definition=definition, payload=dict(signal="Power"))
        change = dict(contextId="core", expectedRevision=before["revision"], level="condensed",
                      summary="Checked", events=["a"], learning=[discovery])
        activate(api, "review", [record("write", "end", "replace", change),
                                  ret("end", "ports.write.done")])
        with sqlite3.connect(state_directory(state) / "orux.db") as db:
            if unsettled:
                # Record an unresolved action in the earlier checkpoint transaction.
                db.execute("""CREATE TRIGGER pending_action AFTER INSERT ON execution_checkpoints
                           WHEN NEW.run=(SELECT run FROM brain_inbox WHERE event='failure')
                           BEGIN INSERT INTO local_intents(run,done) VALUES(NEW.run,0); END""")
            db.execute("""CREATE TRIGGER stop_discovery BEFORE INSERT ON learned_documents
                       BEGIN SELECT RAISE(ABORT,'injected'); END""")
        api("brain/send", eventId="failure", conversationId="other", text="Save")
        expected = "uncertain" if unsettled else "failed"
        receipt = wait(api, "other", "failure", expected)
        assert api("run/get", runId=receipt["runId"])["state"] == expected
        assert api("brain/status")["enabled"] == (not unsettled)
        assert api("brain/contexts") == [before]
        assert not api("document/search", query="Power")["items"]
    if unsettled:
        return
    with sqlite3.connect(state_directory(state) / "orux.db") as db:
        db.execute("DROP TRIGGER stop_discovery")
    with host(state, True) as api:
        assert api("brain/contexts") == [before]
        assert not api("document/search", query="Power")["items"]
        send(api, "again", "other", "Save")
        assert len(api("document/search", query="Power")["items"]) == 1
        assert api("brain/contexts")[0]["pending"] == 0


if __name__ == "__main__":
    for unsettled in (False, True):
        with tempfile.TemporaryDirectory() as folder:
            interrupted_write(Path(folder), unsettled)
