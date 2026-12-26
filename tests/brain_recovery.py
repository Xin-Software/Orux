"""Check scoped management against live command sessions across restart."""
import json
import os
from pathlib import Path
import shlex
import sys
import tempfile
import time

from brain import provider, wait
from brain_profiles import SETUP, Scenario
from workflow_invocation import finish, host, publish, ret, typed_graph
from operator_memory import rejected


def pages(root, config, scenario):
    with host(root, True, configuration=config) as api:
        api("brain/setup", template="sequential", profile="host", **SETUP)
        permits = []
        for i in range(30):
            workflow = f"review{i:02}"
            version = publish(api, typed_graph(workflow, [ret("end", "ports.entry.done")]))["basis"]
            permits.append(dict(workflow=workflow, version=version))
        expiry = int(time.time()) + 4
        eligible = []
        for i, permit in enumerate(permits):
            if i < 8 or i in (10, 14, 20):
                api("brain/permit", **permit, expiresAt=expiry, enabled=True)
            else:
                api("brain/permit", **permit, enabled=True)
                eligible.append(permit["workflow"])
        # After restarting, permits pinned to the original profile become unavailable.
        for i in (9, 19):
            api("brain/permit", **permits[i], environment=":host", enabled=True)
            eligible.remove(permits[i]["workflow"])
    config.update(Brain__HostDirectory=str(root.parent))
    with host(root, True, configuration=config) as api:
        api("brain/profile", profile="host")
        time.sleep(max(0, expiry - time.time()) + .1)
        seen = []
        for offset in (0, 8, 16):
            cmd = f"""orux workflows '{{"offset":{offset}}}' | python3 -c 'import sys,json; print(json.dumps([w["workflow"] for w in json.load(sys.stdin)]))'"""
            value = scenario.execute(api, f"page{offset}", cmd)
            page = json.loads(value)
            seen += page
            if len(page) < 8:
                break
        assert len(page) < 8 and seen == eligible, seen


def reapply(root, config, scenario):
    with host(root, True, configuration=config) as api:
        api("brain/setup", template="sequential", profile="host", **SETUP)
        work = Path(config["Brain__HostDirectory"])
        scenario.commands["hold"] = "touch active; while ! test -f proceed; do sleep .1; done; orux work"
        api("brain/send", conversationId="data", eventId="hold", text="Check work")
        for _ in range(150):
            if (work / "active").exists():
                break
            time.sleep(.05)
        assert (work / "active").exists()
        api("brain/profile", profile="host")
        (work / "proceed").touch()
        assert wait(api, "data", "hold")["reply"] == "Observed []"
        scenario.execute(api, "after", "pwd")
        sessions = {api("run/get", runId=m["runId"])["sessionId"]
                    for m in api("brain/history", conversationId="data")}
        assert len(sessions) == 1


def restore(root, config, scenario):
    with host(root, True, configuration=config) as api:
        original = api("brain/setup", template="sequential", profile="host", **SETUP)["version"]
        scenario.execute(api, "before", "pwd")
    directory = root.parent / "revision2"
    directory.mkdir()
    config.update(Brain__HostDirectory=str(directory))
    with host(root, True, configuration=config) as api:
        rejected("environment_revision_changed", api, "brain/restore", target="default")
        api("brain/profile", profile="host")
        draft = api("workflow/manage/get", id="orux-brain")["draft"]
        design = dict(draft["design"], title="Coordinator B")
        version = publish(api, design, draft["revision"])["basis"]
        for target in ("previous", "default"):
            api("brain/activate", workflow="orux-brain", version=version)
            assert api("brain/restore", target=target)["version"] == original
            assert scenario.execute(api, target, "pwd") == str(directory)
        api("brain/profile", profile="none")
        assert api("brain/restore", target="default")["profile"] == "none"


def receipts(root, config, scenario):
    with host(root, True, configuration=config) as api:
        api("brain/setup", template="sequential", profile="host", **SETUP)
        version = publish(api, typed_graph("review", [ret("end", "ports.entry.done")]))["basis"]
        permit = dict(workflow="review", version=version)
        api("brain/permit", **permit, enabled=True)
        receipts = []
        for event in ("red", "green"):
            request = dict(**permit, key="task1", input={"value": event})
            command = "orux delegate " + shlex.quote(json.dumps(request))
            conflict = command.replace(f'"{event}"', '"replacement"')
            if event == "green":
                # Simulate a lost acknowledgement. The parent sees no result or child ID.
                command += " >/dev/null"
            result = scenario.execute(api, event, command + " && ! " + conflict + " 2>/dev/null")
            receipts.append(json.loads(result) if result else None)
        for task in api("brain/subscriptions", conversationId="data"):
            finish(api, task["runId"])
        # Do not kill an unrelated model request reporting a completed review.
        for _ in range(300):
            history = api("brain/history", conversationId="data")
            if len(history) == 4 and all(m["state"] == "handled" for m in history):
                break
            time.sleep(.05)
        else:
            raise AssertionError(history)
        api("brain/permit", **permit, enabled=False)
    with host(root, True, configuration=config) as api:
        project = """python3 -c 'import orux,json
fields = ("eventId", "contextId", "parent", "key", "input", "runId")
print(json.dumps([{k:t[k] for k in fields} for t in orux.request("work")]))'"""
        tasks = json.loads(scenario.execute(api, "list", project, "other"))
        assert len(tasks) == 2 and tasks[0]["runId"] != tasks[1]["runId"]
        for task, receipt, event in zip(tasks, reversed(receipts), ("green", "red")):
            assert task["eventId"] == event and task["contextId"] == "data", task
            source, = api("brain/history", conversationId="data", eventId=event)
            assert task["key"] == "task1" and task["parent"] == source["runId"]
            assert event in task["input"]
            query = json.dumps(dict(parent=task["parent"], key="task1"))
            cmd = "orux work " + shlex.quote(query) + """ | python3 -c 'import sys,json
task, = json.load(sys.stdin)
print(json.dumps(task["receipt"]))'"""
            result = scenario.execute(api, "read-" + event, cmd, "other")
            recovered = json.loads(result)
            assert recovered["status"] == "accepted" and recovered["runId"] == task["runId"]
            assert recovered["parent"] == task["parent"] and recovered["version"] == version
            if receipt:
                assert recovered == receipt
            for _ in range(2):
                api("brain/reconcile", runId=task["runId"])
            history = api("brain/history", conversationId="data")
            completed, = [m for m in history if task["runId"] in m["text"] and "completed" in m["text"]]
            assert completed["state"] == "handled"
        assert len(api("brain/subscriptions", conversationId="data")) == 2


def check(test):
    import pwd
    with tempfile.TemporaryDirectory() as directory:
        root = Path(directory) / "state"
        root.mkdir(mode=0o700)
        work = Path(directory) / "work"
        work.mkdir()
        scenario = Scenario()
        with provider(root, chat=scenario.chat) as (config, _):
            config.update(Brain__HostAccount=pwd.getpwuid(os.getuid()).pw_name,
                          Brain__HostDirectory=str(work))
            test(root, config, scenario)
        print(test.__name__, "passed")


if __name__ == "__main__" and sys.platform == "linux" and os.getuid():
    for test in (pages, reapply, restore, receipts):
        if len(sys.argv) == 1 or test.__name__ in sys.argv:
            check(test)
