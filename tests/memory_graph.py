"""Check graph migration, visibility, supersession and revision handling through Recall."""
import json
from pathlib import Path
import sqlite3
import tempfile

from brain import provider, wait
from callable_brain import call
from operator_memory import rejected
from workflow_invocation import host, state_directory


def exercise(root):
    results = {}
    requests = {}

    def chat(request):
        messages = request["messages"]
        event = json.loads(next(m["content"] for m in messages if m["role"] == "user"))["eventId"]
        if messages[-1]["role"] == "tool":
            results[event] = json.loads(json.loads(messages[-1]["content"])["value"])
        elif event in requests:
            return call("recall", **requests[event])
        return dict(role="assistant", content="Understood")

    def send(event, message, thread="team"):
        api("brain/send", conversationId=thread, eventId=event, text=message)
        return wait(api, thread, event)

    def lookup(event, query, category="dialogue", **extra):
        requests[event] = dict(query=query, evidenceOrder=category, **extra)
        send(event, "Check records.")
        return results[event]

    def ids(view):
        return [t["eventId"] for t in view.get("dialogue", [])]

    with provider(root, chat=chat, window=32768) as (config, _):
        with host(root, True, configuration=config) as api:
            api("brain/setup", identity="Engineer", instructions="Help.", model="check",
                historyLimit=2, recallLimit=3)
            run = send("first", "For the Atlas release use sapphire31.")["runId"]
            send("interruption", "A separate question about gardens.")
            send("other", "Atlas release: private token.", "another")
            send("second", "Correction. Replace the Atlas release setting with amber42.")
            send("third", "Use cobalt85 going forward.")
            send("filler", "Another topic.")
            send("filler2", "Thanks.")
            api("document/define", name="report", version=1, schema=dict(type="object",
                properties={"body": dict(type="string")}, required=["body"]))
            base = dict(name="report", version=1, runId=run, personal=True, expectedRevision=0)
            old = api("document/save", **base, payload=dict(body="previous plan"))["id"]
            new = api("document/save", **base, payload=dict(body="new plan"),
                      links=[dict(kind="supersedes", id=old)])["id"]
        # Rebuild both projections over legacy records.
        with sqlite3.connect(state_directory(root) / "orux.db") as db:
            db.executescript("DROP TABLE exchange_links; DROP TABLE graph_cursor; "
                             "DROP TRIGGER index_document_edge; DROP VIEW document_adjacency; "
                             "DROP TABLE document_edges;")
        with host(root, True, configuration=config) as api:
            view = lookup("check", "sapphire31")
            assert "second" in ids(view) and "first" in ids(view)
            assert dict(kind="supersedes", origin="inferred", **{"from": "event:second"},
                        to="event:first") in view["relationships"]
            assert "other" not in ids(view)
            assert not ids(lookup("private", "event:other"))
            assert not lookup("plain", "sapphire31", follow=False).get("relationships")
            link = dict(newer="third", older="second", kind="supersedes", active=True)
            for field in [dict(older="other"), dict(older="third"), dict(newer="first")]:
                rejected("invalid_relationship", api, "brain/associate", **(link | field))
            for _ in range(2):
                api("brain/associate", **link)
            chain = lookup("chain", "event:first")
            assert ids(chain) == ["first", "second", "third"]
            assert [t["matched"] for t in chain["dialogue"]] == [True, False, False]
            assert [(e["from"], e["to"]) for e in chain["relationships"]
                    if e["kind"] == "supersedes"] == [
                        ("event:second", "event:first"), ("event:third", "event:second")]
            assert ids(lookup("direct", "event:first", follow=False)) == ["first"]
            docs = lookup("doc", old, "document")
            assert [d["id"] for d in docs["documents"]] == [new, old]
            assert docs["relationships"][0]["kind"] == "supersedes"
            api("document/save", **(base | dict(id=new, expectedRevision=1)),
                payload=dict(body="revised without link"))
            assert len(lookup("revision", old, "document")["documents"]) == 1
            api("document/forget", id=new, expectedRevision=2)
            api("brain/associate", **(link | dict(active=False)))
            api("brain/associate", newer="second", older="first", kind="supersedes", active=False)
        with sqlite3.connect(state_directory(root) / "orux.db") as db:
            db.execute("UPDATE graph_cursor SET seq=0")
        with host(root, True, configuration=config) as api:
            assert ids(lookup("withdrawn", "event:first")) == ["first"]
            assert not lookup("unlinked", old, "document").get("relationships")
            for newer, older, kind in [("third", "first", "related"),
                                       ("third", "second", "supports"),
                                       ("second", "first", "contradicts")]:
                api("brain/associate", newer=newer, older=older, kind=kind, active=True)
            triangle = lookup("triangle", "event:first")
            assert ids(triangle) == ["first", "second", "third"]
            assert {edge["kind"] for edge in triangle["relationships"] if edge["origin"] == "operator"} == {
                "related", "supports", "contradicts"}
            # A direct match can also arrive as a neighbour of another match.
            overlap = lookup("overlap", "sapphire31 amber42")
            assert [t["eventId"] for t in overlap["dialogue"] if t["matched"]] == ["first", "second"]
            hidden = api("document/save", **dict(base, personal=False),
                         payload=dict(body="private report"))["id"]
            safe = api("document/save", **base, payload=dict(body="public report"),
                       links=[dict(kind="supports", id=hidden)])["id"]
            assert hidden not in json.dumps(lookup("safe", safe, "document"))
            for number in range(10):
                api("document/save", **base, payload=dict(body=f"review {number}"),
                    links=[dict(kind="supports", id=old)])
            crowded = lookup("crowded", old, "document")
            selected = [doc["id"] for doc in crowded["documents"]]
            assert len(set(selected)) == 3
            assert [(e["from"], e["to"]) for e in crowded["relationships"]
                    if e["kind"] == "supports"] == [
                        ("document:" + source, "document:" + old) for source in selected if source != old]
            api("document/save", **dict(base, id=old, expectedRevision=1),
                payload=dict(body="updated plan"))
            assert len(lookup("changed", old, "document")["documents"]) == 1


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        exercise(Path(folder))
