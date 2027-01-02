"""Test versioned retrieval and late embedding responses against the running host."""

import argparse
import json
import tempfile
import threading
import time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path

from brain import wait
from operator_memory import rejected
from workflow_invocation import finish, host, publish, ret, typed_graph


class Provider(BaseHTTPRequestHandler):
    started = threading.Event()
    resume = threading.Event()
    outage = False
    failures = 0

    def log_message(self, *args):
        pass

    def do_POST(self):
        assert self.path == "/v1/embeddings"
        body = json.loads(self.rfile.read(int(self.headers["Content-Length"])))
        text = body["input"]
        assert body["model"] in {"fixture", "other"}
        if text.startswith("hold"):
            self.started.set()
            self.resume.wait(5)
        if text == "retry-marker":
            Provider.failures += 1
            self.send_error(503)
            return
        if self.outage:
            self.send_error(503)
            return
        vector = [0, 1] if text in {"current", "synonym", "unrelated synonym"} else [1, 0]
        self.send_response(200)
        self.send_header("Content-Type", "application/json")
        self.end_headers()
        self.wfile.write(json.dumps(dict(model=body["model"], data=[dict(embedding=vector)])).encode())


def semantic(api, query):
    return api("document/search", query=query, semantic=True)


def complete(api):
    for _ in range(100):
        result = semantic(api, "distant")
        if result["semanticComplete"]:
            return result["items"]
        time.sleep(0.05)
    raise AssertionError("missing vectors")


def check_recall(api, run, current):
    api("brain/setup", identity="Atlas", instructions="Answer", model="default")
    api("brain/send", conversationId="plain", eventId="plain", text="synonym")
    plain = wait(api, "plain", "plain")
    assert plain["sources"] == [] and plain["reply"] == "fixture: synonym", plain

    # Return the evidence directly so the fixture cannot invent the source or content.
    draft = api("workflow/manage/get", id="orux-brain")["draft"]
    graph = draft["design"]
    entry, orient = graph["rows"][:2]
    orient["configuration"] = dict(method="recall")
    orient["value"] = dict(kind="literal", value=json.dumps(dict(query="synonym", semantic=True)))
    orient["routes"][0]["to"] = "reply"
    graph["rows"] = [entry, orient, ret("reply", "ports.orient.done")]
    version = publish(api, graph, draft["revision"])["basis"]
    api("brain/activate", workflow="orux-brain", version=version)
    api("brain/send", conversationId="new", eventId="recall", text="synonym")
    reply = wait(api, "new", "recall")
    assert reply["sources"] == [dict(runId=run, revision=2, documentId=current["id"])], reply
    document, = json.loads(reply["reply"])["documents"]
    assert document["source"] == run and document["id"] == current["id"], document
    assert document["revision"] == 2 and document["evidence"] == current["payload"], document


def exercise(state, port, recall):
    config = dict(ORUX_EMBEDDING_MODEL="fixture", ORUX_EMBEDDING_PORT=str(port))
    schema = dict(type="object", properties={"label": dict(type="string"),
                                            "body": dict(type="string")}, required=["body"])
    definition = dict(name="report", version=1, schema=schema,
                      index=dict(exact=["label"], semantic=["body"]))
    with host(state, True, configuration=config) as api:
        publish(api, typed_graph("reports", [ret("reply", "ports.entry.done")]))
        session = api("session/start", workflow="reports")["sessionId"]
        run = api("run/submit", sessionId=session, input={"value": "source"},
                  idempotencyKey="source")["runId"]
        finish(api, run)
        rejected("invalid_index", api, "document/define",
                 **{**definition, "index": dict(exact=["missing"], semantic=[])})
        api("document/define", **definition)
        rejected("definition_conflict", api, "document/define", **definition)
        edit = dict(name="report", runId=run, version=1, expectedRevision=0, personal=True)
        rejected("invalid_document", api, "document/save", **edit, payload={"body": 42})
        old = api("document/save", **edit, payload=dict(body="hold old"))
        assert Provider.started.wait(5)
        revised = dict(edit, id=old["id"], expectedRevision=1,
                       payload=dict(label="---", body="current"))
        current = api("document/save", **revised)
        rejected("document_conflict", api, "document/save", **revised)
        assert api("document/search", query="current")["items"] == [current]
        assert not api("document/search", query="old")["items"]
        assert not semantic(api, "current")["semanticComplete"]
        Provider.resume.set()
        assert complete(api) == []
        assert semantic(api, "synonym")["items"] == [current]
        # Even a backlog of unembedded revisions must not hide older experiences.
        backlog = [api("document/save", **edit, payload=dict(body=f"distractor {i}"))
                   for i in range(130)]
        result = semantic(api, "synonym")
        assert result["items"] == [current] and not result["semanticComplete"], result
        if recall:
            check_recall(api, run, current)
            return
        for item in backlog:
            api("document/forget", id=item["id"], expectedRevision=1)
        Provider.outage = True
        for term in ("current", "---", run, current["id"]):
            result = semantic(api, term)
            assert result["items"] == [current] and not result["semanticComplete"]
        Provider.outage = False
        api("document/define", **dict(definition, version=2,
                                      schema=dict(schema, required=["body", "label"])))
    with host(state, True, configuration=config) as api:
        assert api("document/read", id=old["id"], revision=1) == old
        assert api("document/type", name="report", version=1) == definition
        assert api("document/read", id=old["id"]) == current
        migration = dict(revised, version=2, expectedRevision=2)
        rejected("document_conflict", api, "document/save", **migration)
        rejected("invalid_document", api, "document/migrate",
                 **dict(migration, payload=dict(body="bad")))
        migrated = api("document/migrate", **migration)
        assert migrated["version"] == 2 and migrated["revision"] == 3
        Provider.started.clear()
        Provider.resume.clear()
        linked = api("document/save", **edit, payload=dict(body="hold delete"),
                     links=[dict(kind="supports", id=migrated["id"])])
        assert Provider.started.wait(5)
        assert api("document/search", query="delete", follow=True)["items"] == [linked, migrated]
        api("document/forget", id=linked["id"], expectedRevision=1)
        Provider.resume.set()
        assert complete(api) == []
        assert not semantic(api, "delete")["items"]
        rejected("unknown_document", api, "document/read", id=linked["id"])
        unrelated = api("document/save", **dict(edit, personal=False), payload=dict(body="unrelated"))
        assert not api("document/recall", query="unrelated")
        assert complete(api)
        assert semantic(api, "unrelated synonym")["items"][:2] == [migrated, unrelated]
        assert semantic(api, "---")["items"][0] == migrated
        assert api("document/search", query="unrelated synonym", semantic=True,
                   personal=True, name="report")["items"] == [migrated]
        assert not api("document/search", query="current", semantic=True,
                       name="other")["items"]
        api("document/define", name="incident", version=1, schema=schema)
        incident = api("document/save", **dict(edit, name="incident"), payload=dict(body="case"),
                       links=[dict(kind="supports", id=unrelated["id"]),
                              dict(kind="supports", id=migrated["id"])])
        assert api("document/search", query=incident["id"], follow=True,
                   personal=True)["items"] == [incident, migrated]
        assert api("document/search", query="case", follow=True,
                   name="incident")["items"] == [incident]
        assert api("document/recall", query="current") == [migrated]
        api("document/save", **edit, payload=dict(body="current summary"))
        assert len(api("document/recall", query="current")) == 1
        assert len(api("document/search", query="current")["items"]) == 2

        api("document/save", **edit, payload=dict(body="retry-marker"))
        for _ in range(100):
            if Provider.failures >= 3:
                break
            time.sleep(0.05)
        time.sleep(0.75)
        assert Provider.failures == 3
        assert not semantic(api, "current")["semanticComplete"]
        assert api("document/search", query="retry-marker")["items"]

    other = dict(config, ORUX_EMBEDDING_MODEL="other")
    with host(state, True, configuration=other) as api:
        result = semantic(api, "synonym")
        assert not result["items"] and not result["semanticComplete"]

    with host(state, True) as api:
        assert not semantic(api, "current")["semanticComplete"]
        assert not api("document/search", query="delete")["items"]


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--recall", action="store_true")
    args = parser.parse_args()
    with ThreadingHTTPServer(("127.0.0.1", 0), Provider) as server:
        threading.Thread(target=server.serve_forever, daemon=True).start()
        with tempfile.TemporaryDirectory() as folder:
            exercise(Path(folder), server.server_port, args.recall)
        server.shutdown()
    print("Default and explicit document recall passed." if args.recall else
          "Document versions, migration, links, outage and delayed responses passed.")
