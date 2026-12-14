"""Kill the actual service on each side of session transaction boundaries."""

import sqlite3
import time
import websocket
from contextlib import suppress
from pathlib import Path
from tempfile import TemporaryDirectory

from session_contexts import graph, set_value
from workflow_invocation import ROOT, caller, host, publish, ret, route, row, waiting

probe = ROOT / "tests/qualification/ModuleAuthoring/bin/Debug/net11.0/ModuleAuthoring"


def exercise(path, point):
    kind = point.split("-")[1]
    read = ret("ret", "vars.session.count")
    increment = dict(set_value("increment", "count", 1, "ret"), op="add")
    with host(
        path, False, binary=probe, args=["--session-crash", point], crashed=True
    ) as api:
        session = api("session/start")["sessionId"]
        rows = [increment, read]
        if kind == "parallel":
            rows = [
                row(
                    "fork",
                    "Parallel",
                    "",
                    [route("a", "A", "increment"), route("b", "B", "second")],
                ),
                dict(increment, routes=[route("done", "Done", "join")]),
                set_value("second", "other", 2, "join"),
                row("join", "Join", "", [route("done", "Done", "ret")]),
                read,
            ]
        if kind in ("resume", "cancel"):
            rows = [
                dict(increment, routes=[route("done", "Done", "ask")]),
                row("ask", "Text input", "Resume?", [route("done", "Done", "ret")]),
                read,
            ]
        if kind in ("nested", "independent", "cancel"):
            key = "workflow:worker@" + publish(api, graph("worker", rows))["basis"]
            call, returns = caller(api, "invoke", "Call workflow", key)
            if kind == "independent":
                call["childSessions"] = {key: dict(name="dev")}
            rows = [call, *returns]
        publish(api, graph("owner", rows, ("count", "other")))
        rid = api(
            "run/submit",
            workflow="owner",
            sessionId=session,
            input={"value": "test"},
            idempotencyKey="root",
        )["runId"]
        if kind in ("resume", "cancel"):
            q = waiting(api, rid)
            for _ in range(200):
                if not api("run/get", runId=rid)["checkout"]["held"]:
                    break
                time.sleep(0.02)
            if kind == "cancel":
                with suppress(websocket.WebSocketConnectionClosedException):
                    api("run/cancel", runId=rid)
            else:
                api(
                    "interaction/respond",
                    interactionId=q["interactionId"],
                    expectedRevision=1,
                    response="yes",
                    idempotencyKey="answer",
                )
    with sqlite3.connect(path / "orux.db") as db:

        def snapshot():
            return db.execute(
                "SELECT v.context,v.name,r.value FROM context_values v JOIN revisions r ON v.current=r.id WHERE context LIKE 'session/%' ORDER BY 1,2"
            ).fetchall()

        prior = snapshot()
        if kind in ("publication", "release"):
            assert bool(prior) == (point != "before-publication"), prior
        if kind == "parallel":
            assert db.execute("SELECT count(*) FROM reconciled").fetchone()[0] == (
                2 if point.startswith("after") else 0
            )
        if kind == "nested":
            assert db.execute("SELECT consumed FROM invocations").fetchone()[0] == int(
                point.startswith("after")
            )
        if kind == "independent":
            assert bool(prior) == point.startswith("after")
        with host(path, False) as api:
            for _ in range(240):
                run = api("run/get", runId=rid)
                if run["state"] not in (
                    "resuming",
                    "running",
                    "queued",
                    "suspended",
                    "cancelling",
                ):
                    break
                time.sleep(0.05)
            assert run["state"] in (
                "completed",
                "uncertain",
                "cancelled",
                "interrupted",
                "failed",
            ), run
            if point == "before-publication" and run["state"] == "interrupted":
                assert not run["checkout"]["held"], run
            current = snapshot()
            assert set(prior) <= set(current), (prior, current)
            assert all(
                value in ("0", "1")
                for _, name, value in current
                if name == "vars.session.count"
            ), current
            if kind == "cancel":
                assert all(value == "0" for _, _, value in current)
            if kind == "parallel" and current:
                assert [v for _, _, v in current] == ["1", "2"]
            if run["state"] == "completed":
                assert any(v == "1" for _, _, v in current), current
            assert not db.execute("PRAGMA foreign_key_check").fetchall()
            print(point, run["state"], flush=True)


if __name__ == "__main__":
    for case in (
        "before-publication",
        "after-publication",
        "before-release",
        "before-nested",
        "after-nested",
        "before-parallel",
        "after-parallel",
        "before-independent",
        "after-independent",
        "before-resume",
        "after-cancel",
    ):
        with TemporaryDirectory() as temp:
            exercise(Path(temp), case)
