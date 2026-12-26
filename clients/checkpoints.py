"""Verify an operator's local checkout against origin without sending paths or remotes to Orux."""
import os
import re
import subprocess

from orux_transport import request


def git(*arguments):
    # Git and its credential helpers do not need Orux authority.
    env = {k: v for k, v in os.environ.items() if not k.startswith("ORUX_")}
    try:
        return subprocess.check_output(["git", *arguments], text=True, timeout=30,
            stderr=subprocess.DEVNULL, env=dict(env, GIT_TERMINAL_PROMPT="0")).strip()
    except (OSError, subprocess.SubprocessError) as error:
        raise ValueError("Git could not verify the checkout and origin branch.") from error


def inspect(branch):
    if not isinstance(branch, str) or not re.fullmatch(r"[A-Za-z0-9_][A-Za-z0-9_./-]{0,199}", branch):
        raise ValueError("Use a branch name without a remote prefix.")
    ref = "refs/heads/" + branch
    git("check-ref-format", ref)
    remote, _, name = git("ls-remote", "--exit-code", "--refs", "origin", ref).partition("\t")
    if name != ref or not re.fullmatch("[0-9a-f]{40}|[0-9a-f]{64}", remote):
        raise ValueError("Git did not return an exact remote branch.")
    return dict(branch=branch, commit=remote, head=git("rev-parse", "--verify", "HEAD"),
                dirty=bool(git("status", "--porcelain", "--untracked-files=normal")))


def checkpoint(ws, method, params):
    identity = dict(name="orux_checkpoint", version=1)
    if method == "checkpoint/check" and set(params) == {"id"}:
        saved = request(ws, "document/read", params)
        if any(saved[key] != value for key, value in identity.items()):
            raise ValueError("Select an Orux checkpoint document.")
        previous = saved["payload"]
        current = inspect(previous["branch"])
        matches = current["commit"] == current["head"] == previous["commit"] and not current["dirty"]
        return dict(current, verifiedCommit=previous["commit"], matches=matches,
                    gap=previous["gap"] or not matches)
    if method != "checkpoint/save" or set(params) != {"runId", "branch"}:
        raise ValueError("Supply runId and branch to save, or id to check.")
    status = inspect(params["branch"])
    status["gap"] = status["dirty"] or status["commit"] != status["head"]
    properties = {key: {"type": "boolean" if isinstance(value, bool) else "string"}
                  for key, value in status.items()}
    schema = dict(type="object", properties=properties, required=list(properties), additionalProperties=False)
    try:
        request(ws, "document/define", dict(identity, schema=schema))
    except ValueError as error:
        if not isinstance(error.args[0], dict) or error.args[0].get("message") != "definition_conflict":
            raise
        if request(ws, "document/type", identity)["schema"] != schema:
            raise ValueError("Incompatible checkpoint definition.") from error
    return request(ws, "document/save", dict(identity, payload=status, runId=params["runId"],
                                              expectedRevision=0))
