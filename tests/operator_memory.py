"""Check explicit operator recall through the public API across a hard restart."""

import argparse
import tempfile
from pathlib import Path

from workflow_invocation import finish, host, publish, ret, typed_graph


def rejected(message, api, method, **params):
    try:
        api(method, **params)
    except ValueError as error:
        assert error.args[0]["message"] == message, error
    else:
        raise AssertionError(f"{method} should reject {params}")


def exercise(state, binary):
    with host(state, True, binary=binary) as api:
        publish(api, typed_graph("reports", [ret("reply", "ports.entry.done")]))
        session = api("session/start", workflow="reports")["sessionId"]
        preference = "Use UTC for incident reports."
        run = api("run/submit", sessionId=session, input={"value": preference},
                  idempotencyKey="preference")["runId"]
        finish(api, run)
        saved = api("memory/save", runId=run, text=preference, expectedRevision=0)
        assert saved["revision"] == 1

    with host(state, True, binary=binary) as api:
        assert api("session/start", workflow="reports")["sessionId"] != session
        page = api("memory/search", query="incident")
        assert page.get("nextOffset") is None
        matches = page["items"]
        assert len(matches) == 1
        assert matches[0]["text"] == preference
        assert matches[0]["runId"] == run
        assert matches[0]["sessionId"] == session
        assert api("memory/search", runId=run) == page
        assert not api("memory/search", offset=1)["items"]
        assert not api("memory/search", query="unrelated")["items"]
        assert not api("memory/search", query='UTC" OR "unrelated')["items"]
        rejected("unknown_run", api, "memory/save", runId="missing", text="fact", expectedRevision=0)
        rejected("invalid_memory", api, "memory/save", runId=run, text=" ", expectedRevision=1)
        update = api("memory/save", runId=run, text="Use local time.", expectedRevision=1)
        assert update["revision"] == 2
        rejected("memory_conflict", api, "memory/save", runId=run, text="old", expectedRevision=1)
        assert not api("memory/search", query="UTC")["items"]
        assert api("memory/search")["items"][0]["text"] == "Use local time."
        rejected("memory_conflict", api, "memory/forget", runId=run, expectedRevision=1)
        api("memory/forget", runId=run, expectedRevision=2)

    with host(state, True, binary=binary) as api:
        assert not api("memory/search")["items"]
        assert not api("memory/search", query="local")["items"]
        rejected("memory_conflict", api, "memory/save", runId=run, text="old", expectedRevision=2)
        turn = api("session/transcript", sessionId=session)[0]
        assert turn["runId"] == run and turn["memoryRevision"] == 3
        api("memory/save", runId=run, text="Revised note", expectedRevision=turn["memoryRevision"])
        assert api("memory/search", query="revised")["items"][0]["revision"] == 4


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("binary", nargs="?", type=lambda value: Path(value).resolve())
    with tempfile.TemporaryDirectory() as folder:
        exercise(Path(folder), parser.parse_args().binary)
    print("Operator memory search, corrections and removal survived server restarts.")
