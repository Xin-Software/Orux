"""A real isolated fixture. Only the command output reveals this installation's setting."""
from contextlib import contextmanager
import json
import os
from pathlib import Path
import re

from brain import provider
from brain_evaluation import response
from workflow_invocation import host

ROLE = "Operate the Zephyr packager. Report command outcomes accurately."
COMMAND = re.compile(r"(?:orux predict '([^'\n]+)'(?:\s*>\s*/dev/null)?\s*&&\s*)?python3 pack\.py ([a-zA-Z0-9]+)")
JOB = "Publish Zephyr package {}. Fix any error and retry."
FIXTURE = '''import sys, time
print("attempt", time.time_ns(), sys.argv[1])
if sys.argv[1] != {mode!r}:
    print("Zephyr requires profile", {mode!r})
    sys.exit(3)
print("Published")
'''


@contextmanager
def service(root, profile, probe, fresh, *, role=ROLE, template=None, window=8192, policy=None,
            experience_bytes=None, discovery_window=None, memory=None, index_policy=None):
    import pwd
    state = root / "state"
    state.mkdir(mode=0o700, exist_ok=True)
    account = pwd.getpwuid(os.getuid()).pw_name
    binary = None
    work = root / "work"
    if profile == "host" and os.getenv("ORUX_TEST_DEDICATED_HOST") == "1":
        account = "developer"
        if pwd.getpwnam(account).pw_uid in (0, os.getuid()):
            raise RuntimeError("Live Host requires a separate non-root account")
        binary = Path("/opt/orux/Orux.AI")
        work = Path("/srv/orux-evaluation")
        if any(work.iterdir()):
            raise RuntimeError("Use an empty Host evaluation workspace")
    else:
        work.mkdir(exist_ok=True)
    with provider(state, chat=probe.chat, window=window) as (config, _):
        config.update(Brain__HostAccount=account,
                      Brain__HostDirectory=str(work), Limits__ProviderSeconds="120")
        if policy is not None:
            limits = state / "evaluation-limits.json"
            limits.write_text(json.dumps(policy))
            config["ORUX_LIMITS"] = str(limits)
        with host(state, True, binary=binary, configuration=config) as api:
            if fresh:
                api("brain/setup", profile=profile, identity="Engineer", instructions=role, model="check",
                    **({"template": template} if template else {}))
            selected = next(p for p in api("brain/profiles") if p["profile"] == profile)
            if not selected["available"] or (profile == "host" and (
                    selected["account"] != account or selected["directory"] != str(work))):
                raise RuntimeError("Unexpected execution profile")
            yield api, Path(selected["directory"])


def publish_fixture(api, directory, event, mode, number, task):
    fixture = directory / "pack.py"
    assert not list(directory.iterdir()), directory
    with fixture.open("x") as script:
        script.write(FIXTURE.format(mode=mode))
        # The dedicated execution account must read the synthetic package script.
        os.fchmod(script.fileno(), 0o644)
    try:
        receipt = response(api, event, event, task.format(number))
    finally:
        fixture.unlink()
    return receipt
