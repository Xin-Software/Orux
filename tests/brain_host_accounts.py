"""Run inside the disposable two-account qualification container."""
from pathlib import Path
import sys
import tempfile
import time

from brain_profiles import Scenario, provider, host, SETUP


def exercise(state, case):
    enabled = case == "enabled"
    user = "absent" if case == "missing" else "developer"
    scenario = Scenario()
    binary = Path("/opt/orux/Orux.AI")
    with provider(state, chat=scenario.chat) as (config, _):
        config.update(Brain__HostAccount=user, Brain__HostDirectory="/home/developer")
        with host(state, True, binary=binary, configuration=config) as api:
            account, = [p for p in api("brain/profiles") if p["profile"] == "host"]
            assert account["available"] == enabled, account
            if not enabled:
                try:
                    api("brain/setup", template="sequential", profile="host", **SETUP)
                except ValueError as error:
                    assert "profile_unavailable" in str(error)
                else:
                    raise AssertionError("An unavailable Host must fail closed.")
                assert not api("brain/status")["configured"]
                print("Rejected unavailable Host:", case)
                return
            api("brain/setup", template="sequential", profile="host", **SETUP)
            command = f"""set -e
test "$(id -un)" = developer
test "$PWD" = /home/developer
test ! -r {state}/orux.db
test ! -w /opt/orux/runtime/brain_host.py
test -z "${{ORUX_TOKEN+x}}"
echo "$ORUX_SOCKET" > endpoint
orux work
python3 -c 'import orux; print(orux.request("work"))'
"""
            assert (state / "orux.db").is_file()
            assert scenario.execute(api, "account", command) == "[]\n[]"
            expired = 'test ! -S "$(cat endpoint)" && echo closed'
            assert scenario.execute(api, "closed", expired) == "closed"
            scenario.commands["cancel"] = "touch /tmp/started; sleep 4; touch /tmp/unexpected"
            api("brain/send", conversationId="data", eventId="cancel", text="Cancel execution")
            for _ in range(200):
                if Path("/tmp/started").exists():
                    break
                time.sleep(.05)
            assert Path("/tmp/started").exists()
            message, = api("brain/history", conversationId="data", eventId="cancel")
            api("run/cancel", runId=message["runId"])
            time.sleep(5)
            assert not Path("/tmp/unexpected").exists()
            print("Separate execution identity, isolated files, command channel and cancellation passed")


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        exercise(Path(folder), sys.argv[1])
