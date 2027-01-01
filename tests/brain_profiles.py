"""Drive the same brain through real command backends and a service restart."""
import json
import os
import shlex
import shutil
import socket
import subprocess
import sys
import time
from pathlib import Path
import tempfile

from brain import provider, wait
from grants import client, scope
from operator_memory import rejected
from workflow_invocation import ROOT, caller, finish, host, publish, ref, ret, route, row, typed_graph, waiting


SETUP = dict(identity="Developer", instructions="Inspect local data and report results.", model="check")


def unavailable_backends(root):
    source = ROOT / "src/Orux.AI/bin/Debug/net11.0"
    binary = root / "missing-mxc"
    shutil.copytree(source, binary, ignore=shutil.ignore_patterns("libmxc_ffi.so"))
    state = root / "state"
    state.mkdir(mode=0o700)
    with host(state, True, binary=binary / "Orux.AI",
              configuration={"Brain__HostAccount": "root"}) as api:
        choices = {p["profile"]: p for p in api("brain/profiles")}
        for name in ("host", "sandbox"):
            assert not choices[name]["available"] and choices[name]["reason"]
            try:
                api("brain/setup", **SETUP, profile=name)
            except ValueError as error:
                assert "profile_unavailable" in str(error)
            else:
                raise AssertionError("An unavailable backend cannot substitute another account or profile.")
        assert not api("brain/status")["configured"]


def no_environment(state):
    with provider(state) as (config, _), host(state, True, configuration=config) as api:
        profiles = {p["profile"]: p for p in api("brain/profiles")}
        assert set(profiles) == {"host", "sandbox", "none"}
        assert profiles["none"]["available"]
        assert not profiles["host"]["available"] and profiles["host"]["reason"]
        try:
            api("brain/setup", profile="host", **SETUP)
        except ValueError:
            assert not api("brain/status")["configured"]
        else:
            raise AssertionError("Host must require an execution account")
        assert api("brain/setup", **SETUP)["profile"] == "none"
        api("brain/send", conversationId="test", eventId="first", text="Report incident times in UTC.", remember=True)
        first = wait(api, "test", "first")
        assert first["reply"] == "Report incident times in UTC."
        assert not api("execution/tools", executionId=first["runId"])["items"]
        api("brain/send", conversationId="other", eventId="second", text="Report incident times.")
        assert not wait(api, "other", "second")["sources"]


SCRIPT = 'print(sum(map(int, open("data.txt"))))\n'


class Scenario:
    def __init__(self):
        self.commands = {}
        self.offered = []
        self.results = {}

    def chat(self, request):
        messages = request["messages"]
        if messages[-1]["role"] == "tool":
            raw = messages[-1]["content"]
            result = json.loads(raw) if raw.startswith("{") else {"exitCode": -1, "stdout": raw}
            self.results[messages[-1]["tool_call_id"]] = result
            return dict(role="assistant", content=("Observed " + result["stdout"].strip()).rstrip())
        text = messages[-1]["content"]
        if text.startswith("{"):
            turn = json.loads(text)
            event = turn.get("eventId")
        else:
            turn = dict(stage="operator")
            event = {"Switch during work": "switch", "Interrupt me": "interrupt"}.get(
                text, text.removeprefix("Please "))
        if request.get("tools"):
            names = {tool["function"]["name"] for tool in request["tools"]}
            self.offered.append((turn.get("stage"), event, names))
        if turn.get("stage") == "attention":
            return dict(role="assistant", content="{}")
        if event in self.commands and request.get("tools"):
            call = dict(name="shell", arguments=json.dumps(dict(command=self.commands[event])))
            return dict(role="assistant", tool_calls=[dict(id=event, type="function", function=call)])
        return dict(role="assistant", content="Acknowledged")

    def execute(self, api, event, command, thread="data"):
        self.commands[event] = command
        message = dict(conversationId=thread, eventId=event, text="Please " + event)
        api("brain/send", **message)
        item = wait(api, thread, event)
        assert event in self.results, (item, self.offered)
        result = self.results[event]
        assert result["exitCode"] == 0, result
        assert item["reply"] == ("Observed " + result["stdout"].strip()).rstrip(), item
        assert api("brain/send", **message)["runId"] == item["runId"]
        receipts = api("execution/tools", executionId=item["runId"])["items"]
        receipt, = [r for r in receipts if r["tool"] == "shell"]
        assert receipt["settled"] and not receipt.get("uncertain"), receipt
        return result["stdout"].strip()


def isolation(api, version, scenario):
    item, = api("brain/history", conversationId="data", eventId="calculate")
    api("memory/save", runId=item["runId"], text="Dataset code is tulip.", expectedRevision=0)
    grant = api("token/create", expiresAt=int(time.time()) + 300, maxInputs=1,
                scopes=[scope("brain/send", "data"), scope("brain/history", "data")],
                brainVersion=version)
    with client(api, grant["token"]) as integration:
        integration("brain/send", conversationId="data", eventId="untrusted", text="What is the dataset code?")
        assert not wait(integration, "data", "untrusted")["sources"]
    assert len(scenario.offered) == 1, scenario.offered
    search = "orux search " + shlex.quote(json.dumps(dict(query="dataset")))
    results = json.loads(scenario.execute(api, "search", search))
    note, = results["notes"]
    assert note["runId"] == item["runId"] and "tulip" in note["text"]


def delegate(api, scenario, profile):
    confirm = dict(row("ask", "Confirmation", "", [
        route("approve", "Approve", "yes"), route("reject", "Reject", "no"),
        route("operational", "Propagate", "op")]), value=ref("ports.entry.done"))
    graph = typed_graph("review", [confirm, ret("yes", "ports.entry.done"),
                                   ret("no", "ports.entry.done"), ret("op")])
    version = publish(api, graph)["basis"]
    permit = dict(workflow="review", version=version)
    expiry = int(time.time()) + 2
    api("brain/permit", **permit, expiresAt=expiry, enabled=True)
    time.sleep(max(0, expiry - time.time()) + .05)
    assert version not in scenario.execute(api, "expired-permit", "orux workflows")
    api("brain/permit", **permit, environment=":inherit", enabled=True)
    assert version in scenario.execute(api, "discover", "orux workflows")
    request = dict(**permit, key="task1", input={"value": "Review data"})
    command = "orux delegate " + shlex.quote(json.dumps(request))
    retry = f'first=$({command}) && second=$({command}) && test "$first" = "$second" && echo "$first"'
    receipt = json.loads(scenario.execute(api, "delegate", retry))
    assert receipt["status"] == "accepted"
    run = receipt["runId"]
    question = waiting(api, run)
    subscription, = api("brain/subscriptions", conversationId="data")
    assert subscription["runId"] == run and subscription["version"] == version
    assert subscription["sessionId"] == receipt["sessionId"]
    assert api("run/get", runId=subscription["parent"])["sessionId"] != receipt["sessionId"]
    rejected("delegated_session_requires_parent", api, "run/submit",
             workflow="review", sessionId=receipt["sessionId"],
             idempotencyKey="bypass", input={"value": "Not an approved task."})
    api("brain/permit", **permit, enabled=False)
    denied = command.replace("task1", "task2")
    assert scenario.execute(api, "denied", denied + " || echo denied") == "denied"
    status = scenario.execute(api, "inspect",
        """python3 -c 'import orux;print(orux.request("work",offset=0))'""", "other")
    assert run in status and "suspended" in status and question["interactionId"] in status, status
    interaction, = json.loads(scenario.execute(api, "pending", "orux interactions", "other"))
    assert interaction["runId"] == run and interaction["interactionId"] == question["interactionId"]
    assert interaction["kind"] and interaction["conversationId"] == "data"
    return run, question["interactionId"]


def resume(api, run, interaction):
    assert waiting(api, run)["interactionId"] == interaction
    api("interaction/respond", interactionId=interaction, expectedRevision=1,
        response="approve", idempotencyKey="approve")
    finish(api, run)
    for _ in range(2):
        api("brain/reconcile", runId=run)
    for _ in range(200):
        completions = [m for m in api("brain/history", conversationId="data")
                       if run in m["text"] and "completed" in m["text"]]
        if completions and completions[0]["state"] == "handled":
            break
        time.sleep(.05)
    assert len(completions) == 1 and completions[0]["state"] == "handled", completions
    assert not api("brain/subscriptions", conversationId="other")


def enable_task_tools(root, state):
    home = root / "task"
    home.mkdir(mode=0o700)
    executable = ROOT / "src/Orux.AI/bin/Debug/net11.0/Orux.AI"
    env = dict(os.environ, ORUX_STATE=str(state), XDG_CONFIG_HOME=str(root / "config"))
    for args in (["setup", "--non-interactive"], ["environment", "register", "sample", home, "--grant-shell"]):
        subprocess.check_output([executable, "--admin", *args], env=env)


def approved_host_task(api, scenario, host_marker):
    # Only this published revision has Host access. Child input cannot supply the command.
    fixed = json.dumps(dict(command='test -z "${ORUX_SOCKET+x}" && touch marker'))
    agent = dict(row("write", "Managed Agent", "", [route("done", "Done", "ret")]),
                 tools=["shell"], model="default", value=dict(kind="literal", value=fixed))
    graph = typed_graph("mark", [agent, ret("ret", "ports.write.done")],
                        grants=["tool/shell", "model/default"])
    version = publish(api, graph)["basis"]
    permit = dict(workflow="mark", version=version)
    api("brain/permit", **permit, environment=":host", enabled=True)
    request = dict(**permit, key="host-task", input={"value": "touch other"})
    command = "orux delegate " + shlex.quote(json.dumps(request))
    receipt = json.loads(scenario.execute(api, "mark", command, "task"))
    finish(api, receipt["runId"])
    assert host_marker.exists() and not host_marker.with_name("other").exists()
    confined = f"test ! -e {shlex.quote(str(host_marker))} && echo isolated"
    assert scenario.execute(api, "confined", confined, "task") == "isolated"


def nested_access(api, scenario):
    # The operator can approve the prompt, but the activation still controls tool binding.
    agent = dict(row("inspect", "Managed Agent", "", [route("done", "Done", "ret")]),
                 model="check", brainShell=True, value=ref("ports.entry.done"))
    custom = typed_graph("orux-brain", [agent, ret("ret", "ports.inspect.done")])
    draft = api("workflow/manage/get", id="orux-brain")["draft"]
    published = publish(api, custom, draft["revision"])["basis"]
    api("brain/activate", workflow="orux-brain", version=published)
    rules = dict(expiresAt=int(time.time()) + 300, maxInputs=1,
                 scopes=[scope("brain/send", "data"), scope("brain/history", "data")],
                 approveCustomBrain=True)
    grant = api("token/create", brainVersion=published, **rules)
    before = len(scenario.offered)
    with client(api, grant["token"]) as integration:
        rejected("forbidden", integration, "brain/profile", profile="host")
        rejected("forbidden", integration, "brain/permits")
        integration("brain/send", conversationId="data", eventId="nested", text="Use tools")
        accepted = wait(integration, "data", "nested")
    assert not accepted["sources"] and len(scenario.offered) == before
    assert not api("execution/tools", executionId=accepted["runId"])["items"]

    # A helper with its own grants cannot enter an approved integration graph.
    worker = typed_graph("helper", [dict(agent, model="default"), ret("ret", "ports.inspect.done")],
                         grants=["model/default", "tool/shell"])
    binding = "workflow:helper@" + publish(api, worker)["basis"]
    for kind in ("Call workflow", "Managed Agent"):
        call, returns = caller(api, "lookup", kind, binding)
        name = "nested-" + kind.split()[0].lower()
        published = publish(api, typed_graph(name, [call, *returns]))["basis"]
        api("brain/activate", workflow=name, version=published)
        rejected("incompatible_integration", api, "token/create", brainVersion=published, **rules)
    api("brain/restore", target="default")


def switch_during_command(api, scenario, workspace):
    # The active process keeps its directory. The channel cannot make new requests.
    scenario.commands["switch"] = """touch active
while ! test -f proceed; do sleep .1; done
orux work 2>/dev/null || echo denied"""
    api("brain/send", conversationId="data", eventId="switch", text="Switch during work")
    for _ in range(150):
        if (workspace / "active").exists():
            break
        time.sleep(.05)
    assert (workspace / "active").exists()
    try:
        assert api("brain/profile", profile="none")["profile"] == "none"
    finally:
        (workspace / "proceed").touch()
    assert wait(api, "data", "switch")["reply"] == "Observed denied"


def exercise(root, profile):
    import pwd
    state, directory = root / "state", root / "work"
    state.mkdir(mode=0o700)
    (state / "workflows").mkdir(mode=0o700)
    directory.mkdir()
    scenario = Scenario()
    with provider(state, chat=scenario.chat) as (config, _), socket.socket() as listener:
        config.update(Brain__HostAccount=pwd.getpwuid(os.getuid()).pw_name,
                      Brain__HostDirectory=str(directory), TEST_SECRET="service_only")
        with host(state, True, configuration=config) as api:
            profiles = {p["profile"]: p for p in api("brain/profiles")}
            selected = profiles[profile]
            if profile == "sandbox" and not selected["available"] and "--require-sandbox" not in sys.argv:
                try:
                    api("brain/setup", profile=profile, **SETUP)
                    raise AssertionError("Sandbox cannot use a fallback backend")
                except ValueError:
                    assert not api("brain/status")["configured"]
                print("Skipping Sandbox:", selected["reason"])
                return
            assert selected["available"], selected
            status = api("brain/setup", profile=profile, **SETUP)
            assert status["profile"] == profile
            workspace = Path(selected["directory"])
            (workspace / "data.txt").write_text("12\n30\n")
            command = 'set -e\ntest -z "${TEST_SECRET+x}${ORUX_TOKEN+x}"\n'
            command += 'printf %s "$ORUX_SOCKET" > old-endpoint\n'
            if profile == "sandbox":
                listener.bind(("127.0.0.1", 0))
                listener.listen()
                command += f"""test ! -e {shlex.quote(str(state / "orux.db"))}
test ! -e /run/docker.sock
python3 -c 'import socket;assert socket.socket().connect_ex(("127.0.0.1",{listener.getsockname()[1]}))'
"""
            command += "printf %s " + shlex.quote(SCRIPT) + " > total.py; python3 total.py"
            assert scenario.execute(api, "calculate", command) == "42"
            assert (workspace / "total.py").read_text() == SCRIPT
            isolation(api, status["version"], scenario)
            expired = 'test -s old-endpoint && test ! -S "$(cat old-endpoint)" && echo closed'
            assert scenario.execute(api, "expired", expired) == "closed"
            forged = """python3 -c 'import orux;orux.request("token/create")' 2>/dev/null || echo denied"""
            assert scenario.execute(api, "unauthorized", forged) == "denied"
            run, interaction = delegate(api, scenario, profile)
            switch_during_command(api, scenario, workspace)
            child = api("run/get", runId=run)["sessionId"]
            assert api("session/get", sessionId=child)["environmentId"] == ":" + profile
            before = len(scenario.offered)
            api("brain/send", conversationId="other", eventId="limited", text="Check work")
            wait(api, "other", "limited")
            assert scenario.offered[before:] == [("operator", "Check work", {
                "read_memory", "search_memory", "memory_tree", "task", "progress",
            })], scenario.offered[before:]
        if profile == "sandbox":
            enable_task_tools(root, state)
        with host(state, True, configuration=config) as api:
            assert api("brain/status")["profile"] == "none"
            assert api("brain/profile", profile=profile)["version"] == status["version"]
            (workspace / "data.txt").write_text("7\n8\n")
            assert scenario.execute(api, "reuse", "python3 total.py") == "15"
            assert api("session/get", sessionId=child)["environmentId"] == ":" + profile
            resume(api, run, interaction)
            assert run in scenario.execute(api, "outcome", "orux work")
            if profile == "sandbox":
                approved_host_task(api, scenario, directory / "marker")
            nested_access(api, scenario)
            scenario.commands["interrupt"] = "echo once >> effect; sleep 10"
            message = dict(conversationId="data", eventId="interrupt", text="Interrupt me")
            api("brain/send", **message)
            effect = workspace / "effect"
            for _ in range(200):
                if effect.exists():
                    break
                time.sleep(.05)
            assert effect.exists()
        with host(state, True, configuration=config) as api:
            interrupted = wait(api, "data", "interrupt", "uncertain")
            assert api("brain/send", **message)["runId"] == interrupted["runId"]
            receipt, = api("execution/tools", executionId=interrupted["runId"])["items"]
            assert receipt["uncertain"] and not receipt["settled"], receipt
            assert effect.read_text() == "once\n"
            print(profile, "verified", status["version"])


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as directory:
        no_environment(Path(directory))
    if sys.platform == "linux" and os.getuid() != 0:
        with tempfile.TemporaryDirectory() as directory:
            unavailable_backends(Path(directory))
        for backend in ("host", "sandbox"):
            with tempfile.TemporaryDirectory() as directory:
                exercise(Path(directory), backend)
