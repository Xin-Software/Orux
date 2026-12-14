"""Exercise packaged server recovery with a blocked writer and a full private mount."""
import errno
import os
import sqlite3
import sys
import tempfile
import time
from concurrent.futures import ThreadPoolExecutor
from contextlib import closing, ExitStack
from pathlib import Path

import websocket

from endurance import provision
from record_queries import records
from sqlite_metrics import reader
from context_capacity import workflow
from workflow_context import context
from workflow_invocation import finish, host, publish, ret, text, typed_graph, waiting


def integrity(state):
    for name in ("orux.db", "elsa.db"):
        with reader(state / name) as db:
            assert db.execute("pragma integrity_check").fetchall() == [("ok",)], name
            assert not db.execute("pragma foreign_key_check").fetchall(), name


def submit(api, key):
    return api("run/submit", workflow="echo", input={"value": key}, idempotencyKey=key)["runId"]


def recover(binary, state, full):
    with host(state, False, binary=binary) as api:
        publish(api, typed_graph("echo", [ret("ret", "ports.entry.done")]))
        publish(api, typed_graph("pause", [text("ask", "ret"), ret("ret", "ports.ask.done")]))
        paused = api("run/submit", workflow="pause", input={"value": "question"},
                     idempotencyKey="pause")["runId"]
        prompt = waiting(api, paused)["interactionId"]
        with ThreadPoolExecutor(1) as pool, closing(sqlite3.connect(state / "orux.db")) as db:
            db.execute("begin immediate")
            try:
                request = pool.submit(submit, api, "blocked")
                time.sleep(0.5)
                assert not request.done(), "Writer bypassed SQLite lock"
            finally:
                db.rollback()
            run = request.result(timeout=15)
        assert finish(api, run)["result"] == "blocked"
        assert submit(api, "blocked") == run
        if full:
            exhaust(api, state)
    integrity(state)
    with host(state, False, binary=binary) as api:
        assert finish(api, run)["result"] == "blocked"
        assert waiting(api, paused)["interactionId"] == prompt
        api("interaction/respond", interactionId=prompt, expectedRevision=1,
            response="restored", idempotencyKey="answer")
        assert finish(api, paused)["result"] == "restored"
        assert finish(api, submit(api, "restored"))["result"] == "restored"
    integrity(state)
    print("Recovered bookmarked and completed runs after contention. Disk full:", full)


def exhaust(api, state):
    # Only the disposable mount created by the launcher can receive the filler.
    mount = state.parent
    size = os.statvfs(mount)
    if not mount.is_mount() or size.f_blocks * size.f_frsize != 32 * 1024**2:
        raise RuntimeError("Expected private 32 MiB mount")
    with tempfile.TemporaryFile(dir=state) as file:
        try:
            for _ in range(33 * 256):
                os.write(file.fileno(), bytes(4096))
        except OSError as error:
            if error.errno != errno.ENOSPC:
                raise
        assert os.statvfs(mount).f_bavail == 0
        try:
            submit(api, "no-space")
        except ValueError as error:
            assert "storage_full" in str(error), error
            print("Full volume rejected admission:", error)
        else:
            raise AssertionError("Admission succeeded without durable space")
    with reader(state / "orux.db") as db:
        assert db.execute("select count(*) from runs").fetchone() == (2,)


def await_file(path):
    for _ in range(200):
        if path.exists():
            return
        time.sleep(0.05)
    raise AssertionError(f"Missing process signal {path.name}")


def settlement(binary, root):
    state, config = provision(binary, root)
    options = dict(binary=binary, args=("--admin", "run"), configuration=config)
    home = root / "home"
    effect = home / "effect"
    with ExitStack() as locks:
        with host(state, True, **options) as api:
            shell = api("workflow/manage/tool-test-session", tool="shell", environmentId="checks")
            command = "touch ready; until test -f release; do sleep .05; done; echo once >> effect"
            run = api("run/submit", sessionId=shell["sessionId"], input={"value": {"command": command}},
                      idempotencyKey="once")["runId"]
            await_file(home / "ready")
            writer = locks.enter_context(closing(sqlite3.connect(state / "orux.db")))
            writer.execute("begin immediate")
            (home / "release").touch()
            await_file(effect)
            # Keep the writer lock until host() kills the process. The result cannot commit.
    integrity(state)
    with host(state, True, **options) as api:
        status = finish(api, run, "uncertain")
        receipt, = records(api, run, "tools")
        assert status["checkout"]["held"] and not receipt["settled"], (status, receipt)
        assert effect.read_text() == "once\n"
        publish(api, typed_graph("echo", [ret("ret", "ports.entry.done")]))
        assert finish(api, submit(api, "independent"))["result"] == "independent"
        assert effect.read_text() == "once\n"
    print("Interrupted process settlement remained uncertain without replay")


def constrained(binary, state):
    value = context("x" * 800000)
    request = dict(workflow="large", input={"value": value}, idempotencyKey="pressure")
    with host(state, True, binary=binary) as api:
        publish(api, workflow("large", [ret("ret", "ports.entry.done")]))
        publish(api, typed_graph("echo", [ret("ret", "ports.entry.done")]))
        prior = submit(api, "prior")
        assert finish(api, prior)["result"] == "prior"
        control = api("run/submit", **dict(request, idempotencyKey="control"))["runId"]
        assert finish(api, control)["result"] == value

    # .NET reads the heap limit in hexadecimal. Constrain only the disposable host.
    config = {"DOTNET_GCHeapHardLimit": "1000000", "DOTNET_PROCESSOR_COUNT": "2"}
    with host(state, True, binary=binary, configuration=config) as api:
        try:
            api("run/submit", **request)
        except (websocket.WebSocketConnectionClosedException, ConnectionError):
            pass
        else:
            raise AssertionError("Expected managed allocation failure during admission")
    log = (state / "service.log").read_text()
    assert "OutOfMemoryException" in log or "Out of memory" in log, log[-1000:]
    integrity(state)
    with host(state, True, binary=binary) as api:
        assert finish(api, prior)["result"] == "prior"
        assert len(api("run/list")) == 2
        restored = api("run/submit", **request)["runId"]
        assert finish(api, restored)["result"] == value
    integrity(state)
    print("Confirmed managed allocation failure at 16 MiB and recovery after restart")


if __name__ == "__main__":
    websocket.setdefaulttimeout(20)
    mode, binary = sys.argv[1:3]
    with tempfile.TemporaryDirectory(dir=sys.argv[3] if mode == "disk" else None) as tmp:
        args = Path(binary).resolve(), Path(tmp)
        if mode == "memory":
            constrained(*args)
        elif mode == "settlement":
            settlement(*args)
        elif mode in ("disk", "recovery"):
            recover(*args, full=mode == "disk")
        else:
            raise ValueError(mode)
