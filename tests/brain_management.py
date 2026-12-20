"""Check the packaged skill and recovery of work from an independently verified Git ref."""
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

from workflow_invocation import ROOT, finish, host, publish, ret, typed_graph


def git(path, *args):
    return subprocess.check_output(["git", "-C", path, "-c", "user.name=Fixture",
        "-c", "user.email=test@example.invalid", *args], text=True).strip()


def exercise(state):
    remote = state / "origin.git"
    work = state / "work"
    git(state, "init", "--quiet", "--bare", "--initial-branch=task", remote)
    git(state, "clone", "--quiet", remote, work)
    (work / "source").write_text("checkpoint")
    git(work, "add", "source")
    git(work, "commit", "-qm", "First checkpoint")
    git(work, "push", "--quiet", "origin", "task")
    original = git(work, "rev-parse", "HEAD")
    with host(state, True) as api:
        publish(api, typed_graph("report", [ret("reply", "ports.entry.done")]))
        run = api("run/submit", workflow="report", idempotencyKey="manage", input={"value":"task"})["runId"]
        finish(api, run)

        def cli(method, **params):
            result = subprocess.run([sys.executable, ROOT / "clients/orux.py", "--url",
                api.base.replace("http:", "ws:") + "/v1/ws", method, json.dumps(params)],
                env=dict(os.environ, ORUX_TOKEN=api.token), cwd=work, text=True, capture_output=True)
            assert result.returncode == 0, result.stderr
            return json.loads(result.stdout)

        (work / "source").write_text("unpublished work")
        saved = cli("checkpoint/save", runId=run, branch="task")
        repeated = cli("checkpoint/save", runId=run, branch="task")
        assert repeated["payload"] == saved["payload"]
        assert saved["payload"]["commit"] == original and saved["payload"]["gap"]
        git(work, "commit", "-qam", "Local only")
        assert not cli("checkpoint/check", id=saved["id"])["matches"]
        shutil.rmtree(work)
        git(state, "clone", "--quiet", remote, work)
        recovered = cli("checkpoint/check", id=saved["id"])
        assert recovered["matches"] and recovered["gap"]
        assert (work / "source").read_text() == "checkpoint"
        assert any(r["type"] == "skill" and r["id"] == "orux" for r in api("resource/list"))


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        exercise(Path(folder))
