"""Real Elsa invocations sharing, isolating and reconciling session state."""

import secrets
import sqlite3
from contextlib import closing
from pathlib import Path
from tempfile import TemporaryDirectory

from workflow_invocation import (
    caller,
    finish,
    host,
    publish,
    ret,
    route,
    row,
    state_directory,
    typed_graph,
    waiting,
)

integer = {"type": "integer"}


def set_value(key, name, value, target, scope="session"):
    return dict(
        row(key, "Set variable", "", [route("done", "Done", target)]),
        variable=name,
        variableScope=scope,
        op="set",
        value={"kind": "literal", "value": value},
    )


def graph(key, rows, names=("count",)):
    design = typed_graph(key, rows, integer)
    design["data"]["variables"] = [
        {"name": n, "scope": "session", "schema": integer, "initialValue": 0}
        for n in names
    ]
    return design


def exercise(state):
    with host(state, False) as api:
        session = api("session/start")["sessionId"]

        def submit(name):
            return api(
                "run/submit",
                sessionId=session,
                workflow=name,
                input={"value": "hello"},
                idempotencyKey=secrets.token_hex(12),
            )["runId"]

        def run(name):
            return finish(api, submit(name))["result"]

        def resume(question):
            api(
                "interaction/respond",
                interactionId=question["interactionId"],
                expectedRevision=1,
                response="yes",
                idempotencyKey=secrets.token_hex(12),
            )

        def read(name):
            return ret("ret", "vars.session." + name)

        publish(api, graph("reader", [read("count")]))
        publish(
            api, graph("writer", [set_value("set", "count", 10, "ret"), read("count")])
        )
        human = row("ask", "Text input", "Resume?", [route("done", "Done", "ret")])
        publish(
            api,
            graph("pause", [set_value("set", "count", 5, "ask"), human, read("count")]),
        )
        first = submit("pause")
        one = waiting(api, first)
        def receipts(run_id):
            with closing(sqlite3.connect(state_directory(state) / "orux.db")) as db:
                return db.execute(
                    "SELECT value FROM mutation_receipts WHERE run=?", (run_id,)
                ).fetchall()

        assert receipts(first) == [("5",)]
        assert run("reader") == 5
        recent = next(s for s in api("session/list") if s["sessionId"] == session)
        assert recent["latestRun"]["workflow"] == "reader"
        assert recent["latestRun"]["state"] == "completed"
        assert recent["latestRun"]["created"]
        pending = next(q for q in api("interaction/list") if q["runId"] == first)
        assert pending["sessionId"] == session
        second = submit("pause")
        two = waiting(api, second)
        assert run("writer") == 10
        for rid, question in [(first, one), (second, two)]:
            resume(question)
            assert finish(api, rid)["result"] == 10
            # A terminal observation may precede dispatch release.
            assert run("reader") == 10
            assert receipts(rid) == [("",)]

        fork = row(
            "split", "Parallel", "", [route("a", "A", "left"), route("b", "B", "right")]
        )
        join = row("join", "Join", "", [route("done", "Done", "ret")])
        for conflict in [True, False]:
            key = "conflict" if conflict else "distinct"
            publish(
                api,
                graph(
                    key,
                    [
                        fork,
                        set_value("left", "count", 21, "join"),
                        set_value(
                            "right", "count" if conflict else "other", 21, "join"
                        ),
                        join,
                        read("count"),
                    ],
                    ("count", "other"),
                ),
            )
            if conflict:
                finish(api, submit(key), "failed")
                assert run("reader") == 10
            else:
                assert run(key) == 21
                publish(api, graph("other-reader", [read("other")], ("other",)))
                assert run("other-reader") == 21

        # An explicit null is a value. A later default cannot initialise it again.
        nullable = {"type": ["string", "null"]}
        optional = {"name": "note", "scope": "session", "schema": nullable}
        write_null = typed_graph(
            "write-null", [set_value("set", "note", None, "ret"), read("note")], nullable
        )
        write_null["data"]["variables"] = [optional]
        publish(api, write_null)
        default = typed_graph("default-note", [read("note")], nullable)
        default["data"]["variables"] = [dict(optional, initialValue="new")]
        publish(api, default)
        assert run("write-null") is None
        assert run("default-note") is None
        with closing(sqlite3.connect(state_directory(state) / "orux.db")) as db:
            assert db.execute("""
                SELECT count(*) FROM revisions r WHERE NOT EXISTS
                (SELECT 1 FROM context_values WHERE current=r.id OR baseline=r.id)
            """).fetchone() == (0,)

        child = graph("child", [set_value("inc", "count", 1, "ret"), read("count")])
        child["rows"][1]["op"] = "add"
        binding = "workflow:child@" + publish(api, child)["basis"]
        # A missing initial value must not erase the caller's type contract.
        call, returns = caller(api, "invoke", "Call workflow", binding)
        empty = graph("missing-baseline", [call, *returns])
        empty["data"]["variables"] = [
            {"name": "count", "scope": "session", "schema": {"type": "string"}}
        ]
        publish(api, empty)
        fresh = api("session/start")["sessionId"]
        failed = api(
            "run/submit",
            sessionId=fresh,
            workflow="missing-baseline",
            input={"value": "hello"},
            idempotencyKey="mismatch",
        )["runId"]
        finish(api, failed, "failed")
        for independent in [False, True]:
            call, returns = caller(api, "invoke", "Call workflow", binding)
            key = "delegated" if independent else "nested"
            if independent:
                call["childSessions"] = {binding: {"name": "developer"}}
            publish(api, graph(key, [call, *returns]))
            if independent:
                assert run(key) == 1
                assert run(key) == 2
                assert run("reader") == 22
                owned = api("session/children", sessionId=session)
                assert len(owned) == 1 and owned[0]["name"] == "developer"
                assert api("session/close-child", sessionId=session, name="developer")[
                    0
                ]["closed"]
            else:
                assert run(key) == 22
                assert run("reader") == 22

        incompatible = typed_graph("wrong-schema", [read("count")])
        incompatible["data"]["variables"] = [
            {
                "name": "count",
                "scope": "session",
                "schema": {"type": "string"},
                "initialValue": "not a number",
            }
        ]
        publish(api, incompatible)
        finish(api, submit("wrong-schema"), "failed")
        assert run("reader") == 22

        # A child waiting for input retains its private baseline. A newer
        # checkout must not be overwritten when the child eventually returns.
        waiting_child = graph(
            "waiting-child",
            [
                set_value("before", "other", 123, "write"),
                set_value("write", "count", 66, "ask"),
                human,
                read("count"),
            ],
            ("count", "other"),
        )
        pinned = "workflow:waiting-child@" + publish(api, waiting_child)["basis"]
        call, returns = caller(api, "invoke", "Call workflow", pinned)
        publish(api, graph("waiting-parent", [call, *returns]))
        parent = submit("waiting-parent")
        question = waiting(api, parent)
        assert run("reader") == 22
        assert run("writer") == 10
        resume(question)
        finish(api, parent, "failed")
        assert run("reader") == 10 and run("other-reader") == 21

        # A successful suspension publishes root values, never an unfinished arm.
        ask = dict(human, routes=[route("done", "Done", "join")])
        paused = graph(
            "paused-branch",
            [
                fork,
                set_value("left", "count", 50, "ask"),
                set_value("right", "other", 88, "join"),
                ask,
                join,
                read("count"),
            ],
            ("count", "other"),
        )
        publish(api, paused)
        pending = submit("paused-branch")
        question = waiting(api, pending)
        assert run("reader") == 10 and run("other-reader") == 21
        assert run("writer") == 10
        resume(question)
        finish(api, pending, "failed")
        assert run("reader") == 10 and run("other-reader") == 21

        local = graph(
            "historical",
            [
                set_value("local", "private", 5, "ask", "run"),
                human,
                ret("ret", "vars.private"),
            ],
        )
        local["data"]["variables"].append(
            {"name": "private", "scope": "run", "schema": integer, "initialValue": 0}
        )
        publish(api, local)
        pending = submit("historical")
        question = waiting(api, pending)
        run("writer")
        resume(question)
        assert finish(api, pending)["result"] == 5

        from workflow_cancellation import graph as race_graph
        from workflow_scheduling import pending as prompts

        race = race_graph(api)
        race["data"]["variables"] = [
            {"name": "count", "scope": "session", "schema": integer, "initialValue": 0}
        ]
        for arm, value in zip(race["rows"][1]["routes"], [41, 42]):
            name = arm["to"]
            arm["to"] = "set-" + name
            race["rows"].append(set_value(arm["to"], "count", value, name))
        publish(api, race)
        rid = api(
            "run/submit",
            sessionId=session,
            workflow=race["id"],
            input={"value": None},
            idempotencyKey="session-race",
        )["runId"]
        first = next(q for q in prompts(api, rid, 2) if q["title"] == "Text")
        resume(first)
        finish(api, rid)
        assert run("reader") == 41


if __name__ == "__main__":
    with TemporaryDirectory() as directory:
        exercise(Path(directory))
    print(
        "Interleaving, Join conflicts, nested and independent session contexts passed"
    )
