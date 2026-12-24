"""Disposable administrator-provisioned home and project. Never point at live data."""

import ipaddress
import json
import os
import secrets
import shutil
import socket
import subprocess
import sys
import tempfile
import time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from threading import Thread
from pathlib import Path

import websocket
from brain_management import git
from grants import http
from registered_tools import HOST, open_service, request
from workflow_invocation import ROOT, caller, finish, publish, ref, ret, route, row, typed_graph


class ToolModel(BaseHTTPRequestHandler):
    """Exercise installed provider configuration without a live model."""

    def log_message(self, *args):
        pass

    def do_POST(self):
        body = json.loads(self.rfile.read(int(self.headers["Content-Length"])))
        last = body["messages"][-1]
        if last["role"] == "tool":
            message = dict(role="assistant", content=last["content"])
            finish_reason = "stop"
        else:
            arguments = json.loads(last["content"])
            tools = [item["function"] for item in body["tools"]]
            tool = next(item for item in tools if "arguments" in item["parameters"]["properties"]) \
                if "arguments" in arguments else tools[0]
            call = dict(id="invoke", type="function", function=dict(
                name=tool["name"], arguments=json.dumps(arguments)))
            message = dict(role="assistant", tool_calls=[call])
            finish_reason = "tool_calls"
        response = json.dumps(dict(
            id="chatcmpl-qualification", object="chat.completion", created=1, model=body["model"],
            choices=[dict(index=0, message=message, finish_reason=finish_reason)],
            usage=dict(prompt_tokens=24, completion_tokens=12, total_tokens=36)
        )).encode()
        self.send_response(200)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(response)))
        self.end_headers()
        self.wfile.write(response)


home, project = map(Path, sys.argv[1:3])
if len(sys.argv) == 4:
    HOST = Path(sys.argv[3]).resolve()
with tempfile.TemporaryDirectory() as temp, ThreadingHTTPServer(("127.0.0.1", 0), ToolModel) as model:
    Thread(target=model.serve_forever, daemon=True).start()
    root = Path(temp)
    env = {
        **os.environ,
        "ORUX_STATE": str(root / "state"),
        "XDG_CONFIG_HOME": str(root / "config"),
        "ORUX_TOKEN": secrets.token_hex(32),
        "ORUX_CAPTURE_EVIDENCE": "false",
        "TEST_SECRET": "private",
    }

    def admin(*args, value=None):
        return subprocess.check_output([HOST, "--admin", *args], env=env, text=True, input=value)

    admin("setup", "--non-interactive")
    config_path = root / "config/orux/config.toml"
    settings = config_path.read_text() + (
        '\n[providers.simulator]\ntype="ollama"\n'
        f'base_url="http://127.0.0.1:{model.server_port}"\n'
    )

    def configure(grants, *, shell_approval=False):
        text = settings + "\n[access]\ngrants=" + json.dumps(grants) + "\n"
        if shell_approval:
            text += "\n[modules.local_tools]\nshell_approval=true\n"
        config_path.write_text(text)

    shell_grants = [
        "workflow/shell-agent", "provider/simulator", "tool/shell", "workspace/code",
        "workspace-write/code", "environment/dev", "tool/workspace_read",
        "tool/workspace_patch", "tool/attempt_write", "tool/pause",
    ]
    # Existing hard links cross an inode boundary that pathname policy cannot hide.
    marker = root / "private"
    marker.write_text("private")
    os.link(marker, project / "hardlink")
    try:
        admin("workspace", "register", "code", str(project))
        raise AssertionError("registration allowed an external hard link")
    except subprocess.CalledProcessError:
        (project / "hardlink").unlink()
    admin("workspace", "register", "code", str(project))

    def register(*args):
        admin("environment", "register", "dev", str(home), *args)

    programs = root / "programs"
    programs.mkdir()
    program = programs / "calculate"
    program.write_text("""#!/usr/bin/python3 -I
import json, os, sys
from pathlib import Path
try:
    Path(__file__).with_name("forbidden").touch()
except PermissionError:
    pass
except OSError as error:
    assert error.errno == 30
else:
    sys.exit(2)
print(json.dumps({"count": len(sys.argv[2]), "padding": os.getenv("DEMO_TOKEN", "x" * 1500)}))
""")
    program.chmod(0o700)
    with socket.socket() as sock:
        sock.bind(("127.0.0.1", 0))
        port = sock.getsockname()[1]

    def start():
        global ws, proc
        proc = subprocess.Popen([HOST, "--admin", "run", "--port", str(port)], env=env)
        for _ in range(120):
            try:
                ws = open_service(
                    f"ws://127.0.0.1:{port}/v1/ws", env["ORUX_TOKEN"]
                )
                return
            except (OSError, websocket.WebSocketBadStatusException):
                if proc.poll() is not None:
                    raise RuntimeError("server exited")
                time.sleep(0.1)
        raise RuntimeError("timeout")

    def stop():
        ws.close()
        proc.kill()
        proc.wait(timeout=10)

    def rpc(method, **params):
        return request(ws, method, params)

    def tool(name):
        return rpc("workflow/manage/tool-test-session", tool=name, environmentId="dev")[
            "sessionId"
        ]

    def submit(session, args):
        return rpc(
            "run/submit",
            sessionId=session,
            input={"value": args},
            idempotencyKey=secrets.token_hex(16),
        )["runId"]

    def run(session, **args):
        rid = submit(session, args)
        for _ in range(400):
            result = rpc("run/get", runId=rid)
            if result["state"] == "completed":
                if result["checkout"]["held"]:
                    time.sleep(0.025)
                    continue
                return result["result"]
            assert result["state"] in ["queued", "running", "resuming", "suspended"], (
                result,
                rpc("execution/tools", executionId=rid),
            )
            time.sleep(0.025)
        raise RuntimeError("run timeout")

    def settled(rid, expected):
        for _ in range(300):
            status = rpc("run/get", runId=rid)
            if status["state"] == expected and not status["checkout"]["held"]:
                return status
            time.sleep(0.04)
        raise AssertionError(status)

    def check_sandbox_replacement():
        remote = root / "origin.git"
        git(root, "init", "--quiet", "--bare", "--initial-branch=task", remote)

        def sandbox(name):
            directory = root / name
            directory.mkdir()
            git(root, "clone", "--quiet", "--no-local", remote, directory / "work")
            admin("environment", "register", name, str(directory), "--grant-shell")
            session_id = rpc("workflow/manage/tool-test-session", tool="shell",
                             environmentId=name)["sessionId"]
            return directory, session_id

        def checkpoint(directory, method, **params):
            output = subprocess.check_output([
                sys.executable, ROOT / "clients/orux.py", "--url", f"ws://127.0.0.1:{port}/v1/ws",
                method, json.dumps(params),
            ], cwd=directory / "work", env=env, text=True)
            return json.loads(output)

        original, first = sandbox("original")
        result = run(first, command='echo checkpoint > "$HOME/work/source"')
        assert result["exitCode"] == 0
        work = original / "work"
        git(work, "add", "source")
        git(work, "commit", "-qm", "Verified checkpoint")
        git(work, "push", "--quiet", "origin", "task")
        commit = git(work, "rev-parse", "HEAD")
        rid = submit(first, {"command": 'echo unpublished >> "$HOME/work/source"'})
        assert settled(rid, "completed")["result"]["exitCode"] == 0
        saved = checkpoint(original, "checkpoint/save", runId=rid, branch="task")
        assert saved["payload"]["commit"] == commit and saved["payload"]["gap"]
        stop()
        admin("environment", "retire", "original")
        shutil.rmtree(original)
        start()

        replacement, second = sandbox("replacement")
        assert second != first
        recovery = checkpoint(replacement, "checkpoint/check", id=saved["id"])
        assert recovery["matches"] and recovery["verifiedCommit"] == commit
        assert recovery["gap"] and not recovery["dirty"]
        result = run(second, command='cd "$HOME/work" && echo resumed >> source && cat source')
        assert result["exitCode"] == 0 and result["stdout"] == "checkpoint\nresumed\n"

    def connect(session, address, port):
        command = f"""python -c 'import socket; socket.create_connection(("{address}", {port}), 2)'"""
        return run(session, command=command)["exitCode"] == 0

    def check_network(offline, online):
        # Select a non-loopback host interface without sending traffic to the internet.
        with socket.socket(type=socket.SOCK_DGRAM) as route:
            route.connect(("192.0.2.1", 443))
            address = route.getsockname()[0]
        with socket.socket() as listener:
            listener.bind((address, 0))
            listener.listen()
            listener.settimeout(3)
            target = listener.getsockname()
            assert not connect(offline, *target)
            assert connect(online, *target)
            connection, _ = listener.accept()
            connection.close()
            assert not connect(online, "127.0.0.1", port)

    # Stand in for the service account's CLI without accessing the user's keyring.
    gh = root / "gh"
    credential = root / "credential"
    gh.write_text("""#!/bin/sh
test "$*" = "auth token --hostname github.com" || exit 1
test -z "$GH_TOKEN$GITHUB_TOKEN" || exit 2
cat "${0%/*}/credential"
""")
    gh.chmod(0o700)
    env.update(PATH=str(root) + ":" + env["PATH"], GH_TOKEN="ambient", GITHUB_TOKEN="ambient")
    live = root / "live"
    live.mkdir()
    start()
    try:
        assert "shell" not in rpc("workflow/manage/list")["tools"]
        private_home = root / "private-home"
        private_home.mkdir()
        admin("environment", "register", "private", str(private_home), "--grant-environment")
        catalog = rpc("workflow/manage/list")
        assert "environment/private" in catalog["resources"] and "shell" not in catalog["tools"]
        admin("environment", "register", "live", str(live), "--grant-shell")
        catalog = rpc("workflow/manage/list")
        assert "shell" in catalog["tools"] and "environment/live" in catalog["resources"]
        session = rpc(
            "workflow/manage/tool-test-session", tool="shell", environmentId="live"
        )["sessionId"]
        assert run(session, command="echo ready")["stdout"].strip() == "ready"
        probe = submit(session, {"command": "true"})
        version = settled(probe, "completed")["workflowVersion"]
        binding = dict(workflowVersion=version, environmentId="live")
        approval = rpc("token/create", command=binding, expiresAt=int(time.time()) + 300,
                       scopes=[dict(operation="run/get", resource=probe)])
        assert not approval.get("token")
        parent = approval["grant"]["id"]
        assert rpc("token/inspect", id=parent)["command"] == binding
        rpc.base = f"http://127.0.0.1:{port}"
        # MXC isolates loopback. Relay the bearer through the disposable private home.
        for revoke in (False, True):
            command = """
printf %s "$ORUX_TOKEN" > "$HOME/pending"
mv "$HOME/pending" "$HOME/relay"
while test -e "$HOME/relay"; do sleep 0.05; done
echo "$ORUX_TOKEN"
echo "$ORUX_TOKEN" >&2
"""
            rid = submit(session, {"command": command})
            relay = live / "relay"
            for _ in range(200):
                if relay.exists():
                    break
                time.sleep(0.05)
            try:
                bearer = relay.read_text()
                assert bearer and bearer != env["ORUX_TOKEN"]
                assert http(rpc, bearer, "runs/" + probe, 200)["runId"] == probe
                http(rpc, bearer, "runs/" + rid, 403)
                http(rpc, bearer, "resources", 403)
                http(rpc, bearer, "runs/" + probe + "/cancel", 403, {})
                child = next(g for g in rpc("token/list")
                             if g.get("parentId") == parent and g["active"])
                assert not child["canIssue"] and child["expiresAt"] <= time.time() + 60
                if revoke:
                    rpc("token/revoke", id=parent)
                    http(rpc, bearer, "runs/" + probe, 401)
            finally:
                relay.unlink(missing_ok=True)
            output = settled(rid, "completed")["result"]
            assert output["stdout"].strip() == output["stderr"].strip() == "[redacted]"
            http(rpc, bearer, "runs/" + probe, 401)
            assert rpc("token/inspect", id=child["id"])["revoked"]
        assert run(session, command='test -z "${ORUX_TOKEN+present}"')["exitCode"] == 0
        check_sandbox_replacement()
        admin("environment", "set", "live", "DEMO_URL", value="one & two")
        assert run(session, command='printf %s "$DEMO_URL"')["stdout"] == "one & two"
        admin("environment", "set", "live", "DEMO_URL", value="updated")
        assert run(session, command='printf %s "$DEMO_URL"')["stdout"] == "updated"
        admin("environment", "unset", "live", "DEMO_URL")
        assert run(session, command='echo "${DEMO_URL-unset}"')["stdout"].strip() == "unset"
        token = secrets.token_hex(20)
        admin("environment", "set", "live", "DEMO_TOKEN", "--sensitive", value=token)
        listing = admin("environment", "list")
        assert token not in listing
        assert json.loads(listing)["variables"]["live"] == {"DEMO_TOKEN": True}
        result = run(session, command='echo "${#DEMO_TOKEN} $DEMO_TOKEN"; echo "$DEMO_TOKEN" >&2')
        assert result["stdout"].strip() == "40 [redacted]" and token not in str(result)
        for key in ("PATH", "ORUX_RUNTIME", "BASH_ENV", "bad-key"):
            try:
                admin("environment", "set", "live", key, value="override")
            except subprocess.CalledProcessError:
                continue
            raise AssertionError(f"accepted invalid name {key}")
        network = root / "network"
        network.mkdir()
        try:
            admin("environment", "register", "online", str(network), "--inherit-github-auth")
        except subprocess.CalledProcessError:
            pass
        else:
            raise AssertionError("GitHub authentication implicitly enabled networking")
        admin("environment", "register", "online", str(network), "--grant-shell",
              "--allow-network", "--inherit-github-auth")
        online = rpc(
            "workflow/manage/tool-test-session", tool="shell", environmentId="online"
        )["sessionId"]
        assert run(session, command='echo "${GH_TOKEN-unset}"')["stdout"].strip() == "unset"
        for length in (20, 24):
            secret = secrets.token_hex(length)
            credential.write_text(secret + "\n")
            result = run(online, command='echo "${#GH_TOKEN} $GH_TOKEN"; echo "$GH_TOKEN" >&2')
            assert result["stdout"].strip() == f"{length * 2} [redacted]"
            assert secret not in str(result) and secret not in admin("environment", "list")
        assert run(online, command='echo "${DEMO_TOKEN-unset}"')["stdout"].strip() == "unset"
        check_network(session, online)
        check = """set -e
test ! -e /run/docker.sock
test ! -e /run/systemd/resolve/io.systemd.Resolve
test ! -e /etc/ssh/ssh_config
test ! -e /etc/passwd || test /etc/passwd -ef /dev/null
test ! -e /etc/shadow || test /etc/shadow -ef /dev/null
cat /etc/resolv.conf"""
        result = run(online, command=check)
        assert result["exitCode"] == 0, result

        def nameservers(text):
            return [parts[1] for line in text.splitlines()
                    if len(parts := line.split()) >= 2 and parts[0] == "nameserver"]

        addresses = nameservers(Path("/etc/resolv.conf").read_text())
        host = [ipaddress.ip_address(addr) for addr in addresses]
        if all(addr.is_loopback for addr in host) and any(addr.version == 4 for addr in host):
            assert nameservers(result["stdout"]) == ["10.0.2.3"]
        assert run(session, command="test ! -e /etc/resolv.conf")["exitCode"] == 0
        snapshot = 'python -c "import orux; print(orux.runtime()[\'network\'])"'
        assert run(online, command=snapshot)["stdout"].strip() == "outbound"
        assert run(session, command=snapshot)["stdout"].strip() == "none"
        credential.unlink()
        rid = submit(online, {"command": "touch unexpected"})
        settled(rid, "failed")
        receipt, = rpc("execution/tools", executionId=rid)["items"]
        assert receipt["process"]["error"] == "github_auth_unavailable", receipt
        assert not (network / "unexpected").exists()
        admin("environment", "register", "hidden", str(home))
        assert "environment/hidden" not in rpc("workflow/manage/list")["resources"]
    finally:
        stop()
    admin("environment", "update", "online", str(network), "--grant-shell")
    updated = json.loads(admin("environment", "list"))["environments"]["online"]
    assert not updated["allowNetwork"] and not updated["inheritGitHubAuth"]
    admin("environment", "retire", "online")
    admin("environment", "retire", "private")
    admin("environment", "retire", "hidden")
    admin("environment", "retire", "live")
    admin("environment", "retire", "replacement")

    (programs / "alias").symlink_to(program)
    private = root / "hidden"
    private.write_text("#!/usr/bin/bash\necho 42\n")
    private.chmod(0o700)
    (programs / "escape").symlink_to(private)
    broken = programs / "broken"
    broken.write_text("#!/missing/interpreter\n")
    broken.chmod(0o700)
    register("--programs=" + str(programs))
    isolated = root / "isolated"
    isolated.mkdir()
    # Registered programs must still run without a GitHub login.
    admin("environment", "register", "isolated", str(isolated),
          "--allow-network", "--inherit-github-auth")

    def requires_environment(name, arguments, expected):
        try:
            session = rpc("workflow/manage/tool-test-session", tool=name)["sessionId"]
            submit(session, arguments)
            raise AssertionError("admitted process without an environment")
        except ValueError as error:
            assert expected in str(error), error

    def cli_test(name):
        return subprocess.check_output(
            [HOST, "--admin", "tools", "test", name, "--stdin", "--environment", "dev"],
            input="{}",
            text=True,
            timeout=30,
            env=dict(env, ORUX_PORT=str(port)),
        ).splitlines()

    def wait_dispatch(rid):
        for _ in range(150):
            records = rpc("execution/tools", executionId=rid)["items"]
            if records and records[0]["dispatched"]:
                assert not records[0]["settled"], records
                return
            time.sleep(0.04)
        raise AssertionError(records)

    definitions = [
        dict(name="print_value", description="Print text and a count.",
             executable="/usr/bin/printf",
             arguments=["--", "%s:%s", {"text": {"type": "string"}},
                        {"count": {"type": "integer", "minimum": 1, "maximum": 5}}]),
        dict(name="attempt_write", description="Create a test file.", approval=True,
             executable="/usr/bin/touch", arguments=["forbidden"]),
        dict(name="overflow", description="Exceed output limit.",
             executable="/usr/bin/head", arguments=["-c", "32769", "/dev/zero"]),
        dict(name="pause", description="Wait.", executable="/usr/bin/sleep", arguments=["5"]),
    ]
    output = dict(type="object", properties=dict(count=dict(type="integer"),
                  padding=dict(type="string")), required=["count", "padding"],
                  additionalProperties=False)
    calculate = dict(name="calculate", description="Count characters.",
                     executable=str(programs / "alias"),
                     arguments=["--", {"text": {"type": "string"}}], output=output)
    definitions.extend([
        calculate,
        dict(name="escape", description="Denied.", executable=str(programs / "escape"),
             arguments=[], output={"type": "integer"}),
        dict(name="broken", description="Missing interpreter.", executable=str(broken),
             arguments=[]),
        dict(name="normal_exit", description="Exit like a failed launcher.",
             executable="/usr/bin/bash", arguments=["-c", "exit 126"]),
        dict(name="bad_encoding", description="Invalid UTF-8.", executable="/usr/bin/printf",
             arguments=[r'"\377"'], output={"type": "string"}),
        dict(name="pin", description="Return a number.", executable="/usr/bin/printf",
             arguments=["123456"], output={"type": "integer"}),
        dict(name="flag", description="Return a Boolean.", executable="/usr/bin/printf",
             arguments=["true"], output={"type": "boolean"}),
        dict(name="wrong_scalar", description="Return a Boolean instead of text.",
             executable="/usr/bin/printf", arguments=["true"], output={"type": "string"}),
        dict(name="malformed", description="Invalid JSON.", executable="/usr/bin/printf",
             arguments=["1 2"], output={"type": "integer"}),
        dict(name="mismatch", description="Wrong type.", executable="/usr/bin/printf",
             arguments=["true"], output={"type": "integer"}),
        dict(name="nonzero", description="Fail.", executable="/usr/bin/false",
             arguments=[], output={"type": "integer"}),
    ])
    registry = root / "state/executable-tools.json"
    candidate = root / "candidate.json"

    def save(definition, *options):
        candidate.write_text(json.dumps(definition))
        return admin("tools", "register", str(candidate), *options)

    def reject(definition, *options):
        before = registry.read_bytes()
        try:
            save(definition, *options)
            raise AssertionError("accepted invalid definition")
        except subprocess.CalledProcessError:
            assert registry.read_bytes() == before

    marker.unlink()
    probe = dict(name="probe", description="Must never run.", executable="/usr/bin/touch",
                 arguments=[str(marker)])
    candidate.write_text(json.dumps(probe))
    checked = json.loads(admin("tools", "validate", str(candidate)))
    assert not registry.exists()
    save(probe)
    original = registry.stat().st_ino
    save(probe)
    assert registry.stat().st_ino == original and not marker.exists()
    assert json.loads(admin("tools", "inspect", "probe")) == checked
    reject(dict(probe, description="Different."))
    reject(dict(probe, name="shell"))
    reject(dict(probe, output={"type": "unknown"}), "--replace")
    reject(dict(probe, executable=str(root / "missing")), "--replace")
    admin("tools", "retire", "probe")
    assert json.loads(admin("tools", "list")) == []
    for definition in definitions:
        save(definition)
    save(dict(calculate, name="unassigned"))
    grants = ["environment/dev", "provider/simulator", "workflow/print-agent", "workflow/measure"]
    grants.extend("tool/" + item["name"] for item in definitions)
    grants.extend(["workflow/measure-agent", "workflow/recover-output", "environment/isolated"])
    configure(grants)
    start()
    try:
        admin("environment", "register", "restricted", str(private_home), "--grant-shell")
        catalog = rpc("workflow/manage/list")
        assert "environment/restricted" not in catalog["resources"]
        available = catalog["toolDescriptors"]
        names = {item["id"] for item in available}
        assert "print_value" in names and "shell" not in names, names
        assert "unassigned" not in names
        descriptor = next(d["capabilities"] for d in available if d["id"] == "calculate")
        assert descriptor["outputSchema"] == output, descriptor
        isolated_print = rpc("workflow/manage/tool-test-session", tool="print_value",
                             environmentId="isolated")["sessionId"]
        assert run(isolated_print, text="hello", count=2)["stdout"] == "hello:2"
        unavailable = rpc("workflow/manage/tool-test-session", tool="calculate",
                          environmentId="isolated")["sessionId"]
        rid = submit(unavailable, {"text": "test"})
        settled(rid, "failed")
        receipt, = rpc("execution/tools", executionId=rid)["items"]
        assert receipt["settled"] and receipt["process"]["error"] == "executable_unavailable"
        assert run(tool("calculate"), text="test") == {"count": 4, "padding": "x" * 1500}
        admin("environment", "set", "dev", "DEMO_TOKEN", "--sensitive", value='demo"token')
        assert run(tool("calculate"), text="test") == {"count": 4, "padding": "[redacted]"}
        admin("environment", "unset", "dev", "DEMO_TOKEN")
        kind = next(b["kind"] for b in rpc("workflow/manage/list")["blocks"]
                    if b["kind"].endswith("InvokeTool"))
        step = dict(id="work", title="Count", kind=kind, text="", configuration={"tool":"calculate"},
                    value=ref("ports.entry.done"), routes=[dict(id="Done", label="Done", to="ret")])
        design = typed_graph("measure", [step, ret("ret", "ports.work.Done.count")],
                             {"type": "integer"}, ["environment/dev", "tool/calculate"])
        design["callable"]["input"]["contract"] = descriptor["inputSchema"]
        rev = rpc("workflow/manage/save", id="measure", revision=0, design=design)["revision"]
        rpc("workflow/manage/publish", id="measure", revision=rev)
        measure = rpc("session/start", workflow="measure", environmentId="dev")["sessionId"]
        assert run(measure, text="hello") == 5
        for name, value in [("pin", "123456"), ("flag", "true"), ("pin", "2345")]:
            session = tool(name)
            assert run(session) == (123456 if name == "pin" else True)
            admin("environment", "set", "dev", "PRIVATE_VALUE", "--sensitive", value=value)
            rid = submit(session, {})
            settled(rid, "failed")
            receipt, = rpc("execution/tools", executionId=rid)["items"]
            assert receipt["settled"] and receipt["status"] == "failed", receipt
            admin("environment", "unset", "dev", "PRIVATE_VALUE")
        # Masking must not convert invalid Boolean output into a valid string.
        admin("environment", "set", "dev", "PRIVATE_VALUE", "--sensitive", value="true")
        settled(submit(tool("wrong_scalar"), {}), "failed")
        work = row("work", kind, "", [
            route("Done", "Done", "format"), route("operational", "Failed", "format")
        ])
        work.update(configuration={"tool": "malformed"}, value=dict(kind="literal", value={}))
        recover = row("format", "Format text", "", [route("done", "Done", "ret")])
        recover.update(value=dict(kind="template", value="unexpected success"),
                       recoveryInput=dict(kind="template", value="{{error.code}}"))
        publish(rpc, typed_graph("recover-output", [work, recover, ret("ret", "ports.format.done")],
                                grants=["environment/dev", "tool/malformed"]))
        recovery = rpc("session/start", workflow="recover-output", environmentId="dev")["sessionId"]
        admin("environment", "set", "dev", "PRIVATE_VALUE", "--sensitive", value="demo-token")
        assert settled(submit(recovery, "test"), "completed")["result"] == "tool_output_invalid"
        admin("environment", "unset", "dev", "PRIVATE_VALUE")
        for name, code in [("malformed", 0), ("mismatch", 0), ("nonzero", 1),
                           ("escape", None), ("broken", None), ("bad_encoding", 0)]:
            rid = submit(tool(name), {})
            settled(rid, "failed")
            receipt, = rpc("execution/tools", executionId=rid)["items"]
            assert receipt["settled"] and not receipt.get("uncertain"), receipt
            assert receipt["process"].get("exitCode") == code, receipt
            if code is None:
                assert receipt["process"]["error"] == "executable_unavailable", receipt
        assert run(tool("normal_exit"))["exitCode"] == 126
        assert not (programs / "forbidden").exists()
        program.write_text(program.read_text() + "# changed\n")
        rid = submit(tool("calculate"), {"text": "changed"})
        settled(rid, "failed")
        receipt, = rpc("execution/tools", executionId=rid)["items"]
        assert not receipt["dispatched"], receipt
        program.write_text(program.read_text().removesuffix("# changed\n"))
        literal = "value $HOME; $(pwd)"
        args = {"text": literal, "count": 2}
        requires_environment("print_value", args, "tool_requires_environment")
        session = tool("print_value")
        assert run(session, **args)["stdout"] == literal + ":2"
        try:
            submit(session, dict(args, count=6))
            raise AssertionError("accepted out-of-range argument")
        except ValueError as error:
            assert "count" in str(error), error
        design = json.loads(
            (Path(__file__).resolve().parents[1]
             / "examples/tool-platform/workflows/shell-agent.json").read_text()
        )
        for key, name, payload, field, expected in [
            ("print-agent", "print_value", args, "stdout", literal + ":2"),
            ("measure-agent", "calculate", {"text": literal}, "count", len(literal)),
        ]:
            design["id"] = key
            design["rows"][1].update(provider="simulator", model="check")
            design["rows"][1]["tools"] = [name]
            design["callable"]["grants"] = ["environment/dev", "provider/simulator", "tool/" + name]
            rev = rpc("workflow/manage/save", id=key, revision=0, design=design)["revision"]
            rpc("workflow/manage/publish", id=key, revision=rev)
            agent = rpc("session/start", workflow=key, environmentId="dev")["sessionId"]
            rid = submit(agent, json.dumps(payload))
            assert json.loads(settled(rid, "completed")["result"])[field] == expected
            receipt, = rpc("execution/tools", executionId=rid)["items"]
            assert receipt["tool"] == name and receipt["settled"], receipt
        rid = submit(tool("overflow"), {})
        settled(rid, "failed")
        receipt, = rpc("execution/tools", executionId=rid)["items"]
        assert receipt["settled"] and receipt["process"]["error"] == "output_limit", receipt
        # A suspended background process needs no human response.
        assert json.loads(cli_test("pause")[-1])["exitCode"] == 0
        rid = submit(tool("pause"), {})
        wait_dispatch(rid)
        rpc("run/cancel", runId=rid)
        settled(rid, "cancelled")
        receipt, = rpc("execution/tools", executionId=rid)["items"]
        assert receipt["settled"], receipt
        stop()
        definitions[0]["arguments"][1] = "changed:%s:%s"
        save(definitions[0], "--replace")
        admin("tools", "retire", "calculate")
        admin("environment", "retire", "restricted")
        admin("environment", "retire", "isolated")
        start()
        assert "calculate" not in {d["id"] for d in rpc("workflow/manage/list")["toolDescriptors"]}
        try:
            submit(measure, {"text": "hello"})
            raise AssertionError("retired tool still active")
        except ValueError as error:
            assert "workflow" in str(error), error
        try:
            submit(session, args)
            raise AssertionError("old tool test accepted a replacement executable definition")
        except ValueError as error:
            assert "workflow" in str(error), error
        assert run(tool("print_value"), **args)["stdout"] == "changed:" + literal + ":2"
        stop()
        configure(shell_grants)
        start()
        requires_environment("shell", {"command": "pwd"}, "shell_requires_environment")
        shell = tool("shell")
        assert run(shell, command='printf %s "$0"')["stdout"] == "bash"
        assert run(shell, command='test -z "${ORUX_TOKEN+present}"')["exitCode"] == 0
        assert (
            run(shell, command="pwd; test ! -e /workspace")["stdout"]
            == str(home) + "\n"
        )
        stop()
        admin("environment", "retire", "dev")
        register("code", "read")
        configure(shell_grants, shell_approval=True)
        start()
        shell = tool("shell")
        rid = submit(shell, {"command": "touch forbidden"})

        def approve_write(rid, restart=False):
            for _ in range(150):
                prompts = rpc("interaction/list", runId=rid)
                status = rpc("run/get", runId=rid)
                if (
                    prompts
                    and prompts[0]["state"] == "pending"
                    and not status["checkout"]["held"]
                ):
                    break
                time.sleep(0.04)
            else:
                raise AssertionError(("No quiet approval", status, prompts))
            if restart:
                admin("environment", "register", "live", str(live))
                stop()  # No intervening API request to refresh the server catalog.
                start()
            else:
                admin("environment", "register", "extra", str(private_home))
            rpc(
                "interaction/respond",
                interactionId=prompts[0]["interactionId"],
                response="approve",
                expectedRevision=1,
                idempotencyKey="approve-" + rid,
            )
            status = settled(rid, "completed")
            assert status["result"]["exitCode"] != 0, status
            record = rpc("execution/tools", executionId=rid)["items"][0]
            assert (
                record["approved"]
                and record["process"]["access"] == "read"
                and record["settled"]
            ), record
            assert not (project / "forbidden").exists()

        approve_write(rid, restart=True)
        approval = cli_test("attempt_write")
        assert approval[-1] == "Awaiting a response. Open Requests.", approval
        approve_write(approval[0].split()[-1])
        stop()
        admin("environment", "retire", "dev")
        register(
            "code",
            "write",
            "--share-write=source/.git",
            "--share-read=reference",
            "--timeout=90",
        )
        configure(shell_grants)
        start()
        shell = tool("shell")
        result = run(
            shell,
            command="""set -e
test -z "$TEST_SECRET"
test ! -e /proc/1/root/etc/passwd
test ! -e /etc/passwd
test ! -e /run/docker.sock
test -d "$PWD"
python -m orux --help | grep -q search_text
cat > "$HOME/check.py" <<'PYTHON'
import inspect
from contextlib import redirect_stdout
from io import StringIO

import orux
from orux import filesystem as fs

assert "budget" in inspect.signature(fs.search_text).parameters
assert "SearchIncomplete" in inspect.getdoc(fs.search_text)
assert ">>>" in inspect.getdoc(fs.patch_file)
with redirect_stdout(StringIO()) as guide:
    help(fs.search_text)
assert "except SearchIncomplete" in guide.getvalue()
context = orux.runtime()
assert orux.Runtime.__required_keys__ <= context.keys()
assert context['access']=='write'
fs.create_file('example.txt','demo',overwrite=True)
assert list(fs.search_text('demo', 'example.txt')) == ['example.txt:1: demo']
print('ok')
PYTHON
python "$HOME/check.py"
echo 'raise Exception()' > json.py
exit 7""",
        )
        assert result["exitCode"] == 7 and result["stdout"] == "ok\n", result
        uncaptured = rpc("session/transcript", sessionId=shell)[-1]["shellCalls"][0]
        assert uncaptured["command"] is None and uncaptured["output"] is None, uncaptured
        stop()
        env["ORUX_CAPTURE_EVIDENCE"] = "true"
        start()
        assert run(shell, command='cat "$HOME/check.py" | wc -l')["exitCode"] == 0
        design = json.loads(
            (
                Path(__file__).resolve().parents[1]
                / "examples/tool-platform/workflows/shell-agent.json"
            ).read_text()
        )
        design["callable"]["grants"] = [
            "provider/simulator",
            "environment/dev",
            "workspace/code",
            "workspace-write/code",
            "tool/shell",
        ]
        design["rows"][1].update(provider="simulator", model="check")
        key = design["id"]
        rev = rpc("workflow/manage/save", id=key, revision=0, design=design)["revision"]
        assert not rpc("workflow/manage/check", id=key, revision=rev)["errors"]
        published = rpc("workflow/manage/publish", id=key, revision=rev)
        if web := os.getenv("ORUX_TEST_WEB"):
            from playwright.sync_api import expect, sync_playwright

            client = subprocess.Popen(
                [web, "--no-browser", "--port", "0"],
                env=env,
                text=True,
                stdout=subprocess.PIPE,
            )
            try:
                entry = next(
                    s.strip()
                    for s in client.stdout
                    if s.startswith("http://127.0.0.1:")
                )
                with sync_playwright() as pw:
                    browser = pw.chromium.launch()
                    page = browser.new_page()
                    page.set_default_timeout(8000)
                    page.goto(entry)
                    page.get_by_label("Display name").fill("Disposable environment")
                    page.get_by_label("Server address").fill(f"http://127.0.0.1:{port}")
                    page.get_by_label("API token").fill(env["ORUX_TOKEN"])
                    page.get_by_role("button", name="Save and connect").click()
                    page.get_by_role("link", name="Sessions", exact=True).click()
                    page.get_by_role("button", name="New Session").click()
                    environment = page.get_by_label("Execution environment")
                    environment.select_option("dev")
                    page.get_by_role("button", name="Continue").click()
                    page.get_by_role("button", name="Back").click()
                    expect(environment).to_have_value("dev")
                    page.get_by_role("button", name="Continue").click()
                    page.get_by_label("Published workflow").select_option(key)
                    page.get_by_role("button", name="Create session").click()
                    page.get_by_role("button", name="Session settings").click()
                    expect(
                        page.get_by_text("Environment · dev", exact=True)
                    ).to_be_visible()
                    expect(
                        page.get_by_text("Workspace · code", exact=True)
                    ).to_be_visible()
                    page.get_by_role("button", name="Close").click()
                    command = "echo $((23+19)); echo $((17+2)) >&2; sleep 3; echo done"
                    page.get_by_label("Answer", exact=True).fill(json.dumps({"command": command}))
                    page.get_by_role("button", name="Start workflow").click()
                    live_output = page.locator("[data-shell-live]")
                    expect(live_output).to_contain_text(command)
                    expect(live_output).to_contain_text("42")
                    expect(live_output).to_contain_text("[stderr] 19")
                    call = page.locator(".shell-call")
                    expect(call.locator("summary")).to_contain_text(command)
                    expect(live_output).to_have_count(0)
                    expect(call.locator("pre").first).to_be_hidden()
                    call.locator("summary").click()
                    expect(call).to_contain_text("42 done")
                    expect(call).to_contain_text("[stderr] 19")
                    page.reload()
                    expect(call.locator("summary")).to_contain_text(command)
                    browser.close()
            finally:
                client.terminate()
                client.wait(timeout=10)
        agent = rpc("session/start", workflow=key, environmentId="dev")["sessionId"]
        rid = submit(agent, json.dumps({"command": "echo composed"}))
        for _ in range(200):
            response = rpc("run/get", runId=rid)
            if response["state"] not in ["queued", "running", "resuming", "suspended"]:
                break
            time.sleep(0.04)
        assert (
            response["state"] == "completed"
            and json.loads(response["result"])["stdout"] == "composed\n"
        ), response
        # Worktrees are prepared by an ordinary shell. Each native child sees a
        # distinct directory, with no implicit access to shared repository metadata.
        setup = run(
            shell,
            command="""set -e
mkdir reference
echo reference > reference/data
git init -q source
echo private > source/private
git -C source -c user.email=test@example.invalid -c user.name=fixture commit --allow-empty -qm base
git -C source worktree add -q -b developer-a ../first
git -C source worktree add -q -b developer-b ../second""",
        )
        assert setup["exitCode"] == 0, setup
        delegated = []
        binding = "workflow:" + key + "@" + published["basis"]
        for name in ("first", "second"):
            call, _ = caller(rpc, name, "Call workflow", binding, "join")
            call["routes"] = [r for r in call["routes"] if r["id"] != "operational"]
            call["childSessions"] = {
                binding: {"name": name, "environment": "dev", "directory": name}
            }
            delegated.append(call)
        graph = typed_graph(
            "development",
            [
                row(
                    "fork",
                    "Parallel",
                    "",
                    [route("a", "A", "first"), route("b", "B", "second")],
                ),
                *delegated,
                row("join", "Join", "", [route("done", "Done", "ret")]),
                ret("ret", "ports.entry.done"),
            ],
        )
        publish(rpc, graph)
        development = rpc("session/start", workflow="development", environmentId="dev")[
            "sessionId"
        ]
        command = """set -e
test ! -e ../source/private
test "$(cat ../reference/data)" = reference
if touch ../reference/write; then exit 1; fi
git status --short
git log -1 --oneline
echo done > task
git add task
git diff --cached
git -c user.email=test@example.invalid -c user.name=fixture commit -qm developed
git rev-parse HEAD > committed"""
        finish(rpc, submit(development, json.dumps({"command": command})))
        assert len(rpc("session/children", sessionId=development)) == 2
        for name in ("first", "second"):
            assert (project / name / "task").read_text() == "done\n"
            assert (
                project / name / "committed"
            ).read_text().strip() == subprocess.check_output(
                ["git", "-C", project / name, "rev-parse", "HEAD"], text=True
            ).strip()

        # Fixture model selects the same pinned callable with distinct metadata.
        # Only arguments.input goes to the developer's string input.
        coordinator = json.loads(
            (
                Path(__file__).resolve().parents[1]
                / "examples/tool-platform/workflows/coordinator.json"
            )
            .read_text()
            .replace("workflow:shell-agent@REVISION", binding)
        )
        coordinator["rows"][1].update(provider="simulator", model="check")
        publish(rpc, coordinator)
        team = rpc("session/start", workflow="coordinator", environmentId="dev")[
            "sessionId"
        ]

        def delegate(name, directory, command, review=False):
            args = dict(
                name=name,
                directory=directory,
                readOnly=review,
                arguments=dict(input=json.dumps(dict(command=command))),
            )
            receipt = finish(rpc, submit(team, json.dumps(args)))["result"]
            result = json.loads(json.loads(receipt)["value"])
            assert result["exitCode"] == 0, result
            return result["stdout"].strip()

        for name in ["first", "second", "first"]:
            assert delegate(
                name,
                name,
                """set -e
git status --short
echo update >> task
git add task
git -c user.name=dev -c user.email=test@example.invalid commit -qm correction
git branch --show-current""",
            ).endswith("developer-" + ("a" if name == "first" else "b"))
        assert (
            delegate(
                "review",
                "first",
                """set -e
! touch unauthorized
! touch ../source/.git/unauthorized
git log -1 --format=%s""",
                True,
            )
            == "correction"
        )
        assert not (project / "first/unauthorized").exists()
        assert not (project / "source/.git/unauthorized").exists()
        assert len(rpc("session/children", sessionId=team)) == 3

        read = tool("workspace_read")
        patch = tool("workspace_patch")
        assert run(read, path="example.txt", start=1, count=1)["content"] == "demo\n"
        run(patch, path="example.txt", expected="demo", replacement="changed")
        assert (project / "example.txt").read_text() == "changed"
        # Equivalent fixture, no model involved. Compare result bytes and wall time.
        run(shell, command="for n in 1 2 3; do echo $n > sample$n.txt; done")
        before = time.monotonic()
        inputs = [
            run(read, path=f"sample{n}.txt", start=1, count=1) for n in range(1, 4)
        ]
        mid = time.monotonic()
        answer = run(
            shell,
            command="""python - <<'PY'
from orux.filesystem import search_files,read_file
print(sum(int(read_file(p)) for p in search_files('sample[123].txt')))
PY""",
        )
        end = time.monotonic()
        assert answer["exitCode"] == 0, answer
        assert sum(int(x["content"]) for x in inputs) == int(answer["stdout"]) == 6
        print(
            "3 reads vs 1 Shell, ms and JSON bytes",
            round(1000 * (mid - before)),
            round(1000 * (end - mid)),
            len(json.dumps(inputs)),
            len(json.dumps(answer)),
        )
        assert (
            run(
                shell,
                command="python -c 'import socket;socket.create_connection((\"192.0.2.1\",80),1)'",
            )["exitCode"]
            != 0
        )

        for redirect in ("", " >&2"):
            rid = submit(shell, {"command": "head -c 32769 /dev/zero" + redirect})
            settled(rid, "failed")
            record = rpc("execution/tools", executionId=rid)["items"][0]
            assert record["settled"] and record["process"]["error"] == "output_limit", record
        rid = submit(shell, {"command": 'head -c 2500 /dev/zero | tr "\\0" x'})
        output = settled(rid, "completed")["result"]
        assert output["truncated"] and len(output["stdout"]) <= 512
        data = rpc("execution/artifact", runId=rid, artifactId=output["artifact"], offset=0)
        assert data["text"].startswith("x" * 2500)
        assert run(shell, command="test -f /etc/passwd")["exitCode"] != 0
        assert (
            run(
                shell,
                command="(sleep 0.5; touch detached) </dev/null >/dev/null 2>&1 &",
            )["exitCode"]
            == 0
        )
        time.sleep(0.8)
        assert not (project / "detached").exists()
        interrupted = submit(tool("pause"), {})
        wait_dispatch(interrupted)
        stop()
        start()
        result = rpc("run/get", runId=interrupted)
        assert result["state"] == "uncertain" and result["checkout"]["held"], result
        receipt, = rpc("execution/tools", executionId=interrupted)["items"]
        assert receipt["uncertain"] and not receipt["settled"], receipt
        for hard in (False, False, False, True):
            tag = secrets.token_hex(5)
            effect = project / tag
            rid = submit(
                shell,
                {
                    "command": f"echo start >> {tag}; (sleep 2; echo late >> {tag}) & wait"
                },
            )
            for _ in range(100):
                if effect.exists():
                    break
                time.sleep(0.05)
            assert effect.exists()
            pending = submit(shell, {"command": f"echo replay >> {tag}"})
            assert rpc("run/get", runId=pending)["checkout"]["waiting"]
            if hard:
                stop()
                start()
            else:
                rpc("run/cancel", runId=pending)
                rpc("run/cancel", runId=rid)
            time.sleep(2.2)
            assert effect.read_text() == "start\n", effect.read_text()
            result = rpc("run/get", runId=rid)
            if hard:
                assert result["state"] == "uncertain" and result["checkout"]["held"], (
                    result
                )
                assert rpc("run/get", runId=pending)["checkout"]["waiting"]
            else:
                assert (
                    result["state"] == "cancelled" and not result["checkout"]["held"]
                ), result
        print("Environment, restart, Shell and trusted Python checks passed")
    finally:
        stop()
