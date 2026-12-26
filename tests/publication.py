"""Exercise managed workflow publication through the service API."""

from pathlib import Path
import tempfile
import time

from grants import client, scope
from operator_memory import rejected
from workflow_invocation import host, publish, ret, typed_graph


def exercise(state):
    graph = typed_graph("repeat-me", [ret("reply", "ports.entry.done")])
    with host(state, False) as api:
        initial = publish(api, graph)
        run = api("run/submit", workflow="repeat-me", workflowVersion=initial["basis"],
                  input={"value": "hello"}, idempotencyKey="pinned")
        grant = api("token/create", scopes=[scope("workflow/manage/revise", "repeat-me")],
                    expiresAt=int(time.time()) + 300)
        change = dict(id="repeat-me", revision=initial["revision"], published=initial["basis"],
                      design=dict(graph, title="Repeat"), dataVersion=2,
                      rationale="Clarify the title", evidence="Review 42")
        with client(api, grant["token"]) as agent:
            rejected("forbidden", agent, "workflow/manage/revise", **dict(change, id="other"))
            rejected("forbidden", agent, "workflow/manage/publish", **change)
            rejected("invalid_evidence", agent, "workflow/manage/revise", **dict(change, evidence=" "))
            unsafe = typed_graph("repeat-me", [ret("reply", "ports.entry.done")])
            unsafe["rows"][1]["kind"] = "Call workflow"
            rejected("forbidden", agent, "workflow/manage/revise", **dict(change, design=unsafe))
            rejected("unchanged_workflow", agent, "workflow/manage/revise",
                     **dict(change, design=graph))
            revised = agent("workflow/manage/revise", **change)
            rejected("workflow_changed", agent, "workflow/manage/revise", **change)
        assert revised["basis"] != initial["basis"]

    with host(state, False) as api:
        comparison = api("workflow/manage/compare", id="repeat-me", version=revised["basis"])
        assert comparison["author"] == grant["grant"]["id"]
        assert comparison["rationale"] == change["rationale"]
        assert comparison["evidence"] == change["evidence"]
        assert comparison["previous"] == initial["basis"]
        assert comparison["before"]["title"] == "repeat-me"
        assert comparison["after"]["title"] == "Repeat"
        pinned = api("run/get", runId=run["runId"])
        assert pinned["workflowVersion"] == initial["basis"]
        restored = publish(api, comparison["before"], revised["revision"])
        assert restored["basis"] == initial["basis"]
        saved = api("workflow/manage/save", id=graph["id"], revision=restored["revision"],
                    published=restored["basis"], design=dict(graph, title="Work in progress"),
                    dataVersion=2)
        with client(api, grant["token"]) as agent:
            rejected("unpublished_edits", agent, "workflow/manage/revise",
                     **dict(change, revision=saved["revision"]))
        assert api("workflow/manage/get", id=graph["id"])["draft"] == saved


def brain_protection(state):
    with host(state, True) as api:
        api("brain/setup", template="sequential", identity="Atlas", instructions="Review incidents.", model="default")
        graph = typed_graph("alternate", [ret("reply", "ports.entry.done")])
        initial = publish(api, graph)
        api("brain/activate", workflow="alternate", version=initial["basis"])
        grant = api("token/create", scopes=[scope("workflow/manage/revise", "alternate")],
                    expiresAt=int(time.time()) + 300)
        change = dict(id="alternate", revision=initial["revision"], published=initial["basis"],
                      design=dict(graph, title="Updated"), dataVersion=2,
                      rationale="Clarify the title", evidence="Review 42")
        with client(api, grant["token"]) as agent:
            rejected("forbidden", agent, "brain/activate", workflow="alternate",
                     version=initial["basis"])
            rejected("forbidden", agent, "workflow/manage/revise", **change)
            api("brain/disable")
            rejected("forbidden", agent, "workflow/manage/revise", **change)
            api("brain/restore", target="default")
            rejected("forbidden", agent, "workflow/manage/revise", **change)


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as directory:
        exercise(Path(directory))
    with tempfile.TemporaryDirectory() as directory:
        brain_protection(Path(directory))


def interrupted_publication(state):
    import sqlite3
    import websocket
    from workflow_invocation import state_directory

    ledger = state_directory(state) / "orux.db"
    graph = typed_graph("audit", [ret("reply", "ports.entry.done")])
    with host(state, False) as api:
        initial = publish(api, graph)
        permission = scope("workflow/manage/revise", "audit")
        grant = api("token/create", scopes=[permission], expiresAt=int(time.time()) + 300)
        with sqlite3.connect(ledger) as db:
            db.execute("""CREATE TRIGGER fail_publication BEFORE INSERT ON managed_publications
                          BEGIN SELECT RAISE(ABORT,'simulated failure'); END""")
        with client(api, grant["token"]) as agent:
            try:
                agent("workflow/manage/revise", id="audit", revision=initial["revision"],
                      published=initial["basis"], design=dict(graph, title="Recovered"),
                      dataVersion=2, rationale="Rehearse recovery", evidence="Check 7")
            except (websocket.WebSocketException, ValueError):
                pass
            else:
                raise AssertionError("The fault must prevent acknowledgement")
    with sqlite3.connect(ledger) as db:
        db.execute("DROP TRIGGER fail_publication")
    with host(state, False) as api:
        recovered = api("workflow/manage/get", id="audit")
        assert recovered["published"] != initial["basis"]
        assert recovered["draft"]["basis"] == recovered["published"]
        assert recovered["draft"]["design"]["title"] == "Recovered"
        comparison = api("workflow/manage/compare", id="audit", version=recovered["published"])
        assert comparison["author"] == grant["grant"]["id"]
        assert comparison["evidence"] == "Check 7"
    # The opposite crash boundary leaves an intent but never moves the replacement file.
    with sqlite3.connect(ledger) as db:
        db.execute("""INSERT INTO pending_publications
                      SELECT id,'never-written',basis,revision,design,'old-grant','reason','proof','time'
                      FROM workflow_drafts WHERE id='audit'""")
    with host(state, False) as api:
        assert api("workflow/manage/get", id="audit")["published"] == recovered["published"]
    with sqlite3.connect(ledger) as db:
        assert db.execute("SELECT count(*) FROM pending_publications").fetchone() == (0,)


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as directory:
        interrupted_publication(Path(directory))
