"""Measure application payloads and WAL frames on fresh state.

Run python3 tests/persistence_amplification.py /absolute/path/to/Orux.AI.
Use the same script with both binaries. Checkpoint between operations to count
logical page writes without relying on WAL file size or cumulative frame reuse.
"""

import json
import sqlite3
import sys
import time
from contextlib import closing
from pathlib import Path
from tempfile import TemporaryDirectory

from session_contexts import set_value
from workflow_invocation import finish, host, publish, ref, ret, typed_graph
from workflow_storage_benchmark import graph


def checkpoint(db):
    busy, frames, written = db.execute("PRAGMA wal_checkpoint(RESTART)").fetchone()
    assert busy == 0 and frames == written and frames >= 0
    return frames


def measure(binary, design, values, session):
    with TemporaryDirectory() as directory:
        state = Path(directory)
        with host(state, True, binary=binary) as api, closing(
            sqlite3.connect(state / "orux.db")
        ) as db:
            publish(api, design)
            options = {"sessionId": api("session/start")["sessionId"]} if session else {}
            checkpoint(db)
            frames = 0
            for index, value in enumerate(values):
                run = api(
                    "run/submit",
                    workflow=design["id"],
                    input={"value": value},
                    idempotencyKey=str(index),
                    **options,
                )["runId"]
                assert finish(api, run)["result"] == value
                for _ in range(200):
                    if not db.execute(
                        "SELECT 1 FROM checkouts WHERE holder=?", (run,)
                    ).fetchone():
                        break
                    time.sleep(0.025)
                else:
                    raise TimeoutError("dispatch release")
                frames += checkpoint(db)
            payloads = dict(db.execute("""
                SELECT name,sum(payload) FROM dbstat
                WHERE name IN ('runs','block_values','mutation_receipts','revisions')
                GROUP BY name
            """))
            return {
                "payloadBytes": payloads,
                "walFrames": frames,
                **{
                    key: db.execute(f"PRAGMA {key}").fetchone()[0]
                    for key in ("page_count", "freelist_count", "page_size")
                },
            }


if __name__ == "__main__":
    host_binary = Path(sys.argv[1]).resolve()
    inputs = [{"content": "x" * 200000}] * 2
    print("inputs", json.dumps(measure(host_binary, graph(1, False), inputs, False)))

    assign = set_value("write", "value", "", "ret")
    assign["value"] = ref("ports.entry.done")
    mutation = typed_graph("mutation", [assign, ret("ret", "vars.session.value")])
    mutation["data"]["variables"] = [
        {"name": "value", "scope": "session", "schema": {"type": "string"}}
    ]
    replacements = [str(index) * 50000 for index in range(5)]
    print("session", json.dumps(measure(host_binary, mutation, replacements, True)))
