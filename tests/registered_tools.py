"""Exercise registered tools through the installed CLI, Elsa, Agent Framework and public RPC."""

from contextlib import contextmanager
import json
import os
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
import threading
import secrets
import sqlite3
import socket
import shutil
import subprocess
import sys
import tempfile
import time
import urllib.request

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "clients"))
from record_queries import records
from connections import open_service
from orux import request

HOST = ROOT / "src/Orux.AI/bin/Debug/net11.0/Orux.AI"


class ContextFixture(BaseHTTPRequestHandler):
    def log_message(self, *args):
        pass

    def do_POST(self):
        body = json.loads(self.rfile.read(int(self.headers["Content-Length"])))
        self.server.messages.append(body["messages"])
        self.server.output_limit = body.get("max_completion_tokens")
        self.server.models = getattr(self.server, "models", []) + [body["model"]]
        if body.get("stream"):
            self.send_response(200)
            self.send_header("Content-Type", "text/event-stream")
            self.end_headers()

            def chunk(delta, finish=None, usage=None):
                item = dict(
                    id="chatcmpl-live",
                    object="chat.completion.chunk",
                    created=1,
                    model=body["model"],
                    choices=[dict(index=0, delta=delta, finish_reason=finish)],
                )
                if usage:
                    item["usage"] = usage
                self.wfile.write(("data: " + json.dumps(item) + "\n\n").encode())
                self.wfile.flush()

            chunk(dict(role="assistant", content="Hello"))
            time.sleep(0.55)
            chunk(dict(content=" world"), "stop", dict(prompt_tokens=8, completion_tokens=2, total_tokens=10))
            self.wfile.write(b"data: [DONE]\n\n")
            return
        result = dict(
            id="chatcmpl-context",
            object="chat.completion",
            created=1,
            model=body["model"],
            choices=[dict(index=0, message=dict(role="assistant", content=json.dumps("routine" if "simple" in str(body["messages"][-1]["content"]) else "complex") if body["model"]=="classifier" else "Recorded"), finish_reason="stop")],
            usage=dict(prompt_tokens=300, completion_tokens=4, total_tokens=304),
        )
        if body["model"] == "ordinary-json":
            result["choices"][0]["message"]["content"] = json.dumps("[1,2]")
        if body["model"] in ("multiple-calls", "unselected-call"):
            result["choices"][0] = dict(index=0, finish_reason="tool_calls", message=dict(
                role="assistant", tool_calls=[dict(id=f"call-{n}", type="function", function=dict(
                    name="raw_tool" if body["model"] == "unselected-call" else body["tools"][0]["function"]["name"],
                    arguments='{"input":"sample"}')) for n in range(1, 3 if body["model"] == "multiple-calls" else 2)]))
        if body["model"] == "custom-approvals":
            completed=sum(m['role']=='tool' for m in body['messages'])
            if completed<2:
                result['choices'][0]=dict(index=0,finish_reason='tool_calls',message=dict(role='assistant',tool_calls=[dict(id='count-'+str(completed),type='function',function=dict(name='approved_count',arguments=json.dumps({'text':'one two'})))]))
        data = json.dumps(result).encode()
        self.send_response(200)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(data)))
        self.end_headers()
        self.wfile.write(data)


def exercise(directory, live_model=None, simulator=None):
    host = ROOT / "tests/qualification/ModuleAuthoring/bin/Debug/net11.0/ModuleAuthoring"
    env = {k: os.environ[k] for k in ("PATH", "HOME", "DOTNET_ROOT") if k in os.environ}
    env.update(
        ORUX_TEST_TOOLS="1", ORUX_STATE=str(directory / "state"), XDG_CONFIG_HOME=str(directory / "config")
    )

    def admin(*args):
        return subprocess.check_output([host, "--admin", *args], env=env, text=True)

    admin("setup", "--non-interactive")
    native = os.getenv("ORUX_NATIVE_SHELL_TEST") == "1"
    config = directory / "config/orux/config.toml"
    with config.open("a") as file:
        file.write('\n[modules.test_tools]\nprovider="fixture"\n')
        file.write(
            f'\n[providers.local]\ntype="ollama"\nbase_url="http://127.0.0.1:{11434 if live_model else simulator.server_port}"\n'
        )
        if live_model:
            file.write(
                "\n[limits]\nprovider_timeout_seconds=120\nmax_calls=16\nmax_tool_calls=32\nmax_input_tokens=262144\nmax_output_tokens=16384\nreuse_settled_reservations=true\n"
            )
    base = config.read_text()

    def configure(grants):
        config.write_text(base + "\n[access]\ngrants=" + json.dumps(grants) + "\n")

    grants = [
        "workflow/collection-review", "workflow/echo-string", "workflow/echo-int",
        "workflow/echo-bool", "workflow/echo-array", "workflow/echo-null",
        "workflow/echo-object", "workflow/echo-legacy", "tool/optional_summary",
        "tool/invalid_review", "workflow/review-with-approval", "tool/review_summary",
        "tool/review_changes", "tool/calculate_statistics", "tool/count_words",
        "model/default", "provider/local", "workflow/independent-review",
        "workflow/reviewed-workspace-iteration", "workflow/approval-wrapper", "tool/workspace_read",
        "tool/workspace_list", "tool/workspace_search", "tool/workspace_create",
        "tool/workspace_patch", "workspace/lab", "workspace-write/lab",
        "tool/approved_wait", "tool/approved_count", "skill/development",
    ]
    if native:
        grants.extend(["tool/shell", "environment/checks"])
    configure(grants)
    token = secrets.token_hex(32)
    env.update(ORUX_TOKEN=token)
    admin("workspace", "create", "lab")
    if native:
        home = directory / "home"
        home.mkdir()
        admin("environment", "register", "checks", home)
    workspace = directory / "state/environments/lab"
    shutil.copytree(
        ROOT / "examples/tool-platform/skills/development", directory / "state/skills/development"
    )
    shutil.copytree(ROOT / "examples/tool-platform/fixture", workspace, dirs_exist_ok=True)
    typed_examples = ROOT / "examples/typed-workflows"
    admin("types", "register", typed_examples / "review-result.json")

    def invalid(*args):
        rejection = subprocess.run([host, "--admin", *args], env=env, capture_output=True)
        assert rejection.returncode != 0, args

    spare = directory / "scratch-type.json"
    spare.write_text(json.dumps({"id":"Scratch", "description":"Temporary", "schema":{"type":"integer"}}))
    admin("types", "register", spare)
    invalid("types", "remove", "Scratch")
    admin("types", "retire", "Scratch")
    assert json.loads(admin("types", "remove", "Scratch"))["removed"] == "Scratch"
    with socket.socket() as sock:
        sock.bind(("127.0.0.1", 0))
        port = sock.getsockname()[1]
    url = f"ws://127.0.0.1:{port}/v1/ws"
    with (directory / "host.log").open("w") as log:
        proc = subprocess.Popen(
            [host, "--admin", "run", "--port", str(port)], env=env, stdout=log, stderr=log
        )
    try:
        for _ in range(180):
            if proc.poll() is not None:
                raise RuntimeError((directory / "host.log").read_text())
            try:
                ws = open_service(url, token)
                break
            except OSError:
                time.sleep(0.1)
        else:
            raise AssertionError("Readiness timed out")

        def restart():
            nonlocal ws, proc
            ws.close()
            proc.kill()
            proc.wait(timeout=10)
            with (directory / "host.log").open("a") as log:
                proc = subprocess.Popen(
                    [host, "--admin", "run", "--port", str(port)],
                    env=env,
                    stdout=log,
                    stderr=log,
                )
            for _ in range(180):
                try:
                    ws = open_service(url, token)
                    break
                except Exception:
                    if proc.poll() is not None:
                        raise RuntimeError((directory / "host.log").read_text())
                    time.sleep(0.05)
            else:
                raise AssertionError("Restart timed out")

        @contextmanager
        def restricted():
            configure(["workspace/lab", "tool/workspace_read", "tool/workspace_patch"])
            try:
                restart()
                yield ws
            finally:
                configure(grants)
                restart()

        def rpc(method, **params):
            return request(ws, method, params)

        try:
            rpc("tool/register", manifest="")
        except ValueError as error:
            assert error.args[0]["code"] == -32601, error
        else:
            raise AssertionError("Executable package registration remains available")
        test_env = dict(env, ORUX_PORT=str(port))
        cli = subprocess.run(
            [host, "--admin", "tools", "test", "calculate_statistics", "--stdin"],
            input='{"values":[2,3,10]}',
            capture_output=True,
            text=True,
            env=test_env,
            timeout=30,
        )
        assert cli.returncode == 0 and json.loads(cli.stdout.splitlines()[-1]) == {"mean": 5, "median": 3}, (
            cli.stdout,
            cli.stderr,
        )
        info = rpc("workflow/manage/list")
        kind = next(b["kind"] for b in info["blocks"] if b["kind"].endswith("InvokeTool"))
        assert {"calculate_statistics", "count_words", "workspace_read"} <= {
            d["id"] for d in info["toolDescriptors"]
        }

        def execute(session, payload, connection=None):
            connection = connection or ws
            run = request(
                connection,
                "run/submit",
                dict(
                    sessionId=session,
                    input={"value": payload},
                    idempotencyKey=secrets.token_hex(12),
                ),
            )["runId"]
            for _ in range(2400 if live_model else 200):
                result = request(connection, "run/get", {"runId": run})
                if result["state"] in ("completed", "failed", "cancelled", "uncertain", "interrupted"):
                    return result
                if result["state"]=="suspended" and any(q["state"]=="pending" for q in request(connection,"interaction/list",{"runId":run})):
                    return result
                time.sleep(0.05)
            raise AssertionError("Run did not complete")

        review = json.loads((typed_examples / "review-workflow.json").read_text())
        # The published workflow pins an exact type revision.
        revised = rpc("type/register", id="ReviewResult", description="A later revision", schema={"type":"string"})
        assert revised["revision"] == 2
        review["callable"]["outcomes"][0]["schema"]["$ref"] = "global:ReviewResult@1"
        def publish_typed(graph):
            key = graph["id"]
            revision = rpc("workflow/manage/save", id=key, revision=0, design=graph)["revision"]
            errors = rpc("workflow/manage/check", id=key, revision=revision)["errors"]
            assert not errors, errors
            rpc("workflow/manage/publish", id=key, revision=revision)

        publish_typed(review)
        optional_tool = json.loads(
            (typed_examples / "optional-tool-summary.json").read_text()
        )
        publish_typed(optional_tool)
        for prompt, expected in [("present", "present"), (".", "No summary available")]:
            rid = rpc(
                "run/submit",
                workflow=optional_tool["id"],
                input={"value": prompt},
                idempotencyKey="optional-" + prompt,
            )["runId"]
            for _ in range(240):
                record = rpc("run/get", runId=rid)
                if record["state"] not in ("queued", "running"):
                    break
                time.sleep(0.05)
            assert record["result"] == expected, record
        first = rpc(
            "type/register", id="Leaf", description="Leaf", schema={"type": "integer"}
        )
        middle = rpc(
            "type/register",
            id="Middle",
            description="Middle",
            schema={"type": "array", "items": {"$ref": "global:Leaf"}},
        )
        outer = rpc(
            "type/register",
            id="Outer",
            description="Outer",
            schema={"$ref": "global:Middle"},
        )
        assert set(outer["dependencies"]) == {"global:Leaf@1", "global:Middle@1"}
        rpc("type/register", id="Leaf", description="Leaf", schema={"type": "boolean"})
        middle2 = rpc(
            "type/register",
            id="Middle",
            description="Middle",
            schema={"type": "array", "items": {"$ref": "global:Leaf"}},
        )
        assert (
            middle2["revision"] == 2 and middle2["schema"]["items"]["type"] == "boolean"
        )
        rpc("type/retire", id="Middle")
        old = rpc(
            "type/validate",
            id="Clone",
            description="Old contract",
            schema={"$ref": "global:Middle@1"},
        )
        assert old["schema"] == outer["schema"] and old["dependencies"] == outer["dependencies"]
        consumers = rpc("type/dependencies", id="ReviewResult")
        assert any(item.startswith("workflow:" + review["id"] + "@") for item in consumers), consumers

        reviewed = execute(rpc("session/start", workflow=review["id"])["sessionId"], "sample")
        assert reviewed["result"] == {"accepted": True, "summary": "sample", "findings": []}, reviewed
        if not live_model:
            review = json.loads((typed_examples / "agent-review.json").read_text())
            publish_typed(review)
            reviewed = execute(rpc("session/start", workflow=review["id"])["sessionId"], json.dumps({"description":"agent review"}))
            assert reviewed["result"] == {"accepted":True, "summary":"agent review", "findings":[]}, reviewed

        composition = json.loads((typed_examples / "compose-reviews.json").read_text())
        publish_typed(composition)
        summary = execute(rpc("session/start",workflow=composition["id"])["sessionId"], "composed")
        assert summary["result"] == "composed", summary
        composition["id"] = "incompatible-composition"
        next(r for r in composition["rows"] if r["id"]=="summary")["value"]["source"] = "ports.review.Done.summary"
        revision = rpc("workflow/manage/save",id=composition["id"],revision=0,design=composition)["revision"]
        assert any("incompatible" in e for e in rpc("workflow/manage/check",id=composition["id"],revision=revision)["errors"])
        if not live_model:
            child = json.loads((typed_examples / "optional-approval.json").read_text())
            publish_typed(child)
            parent = json.loads((typed_examples / "approval-agent.json").read_text())
            pinned = rpc("workflow/manage/get", id=child["id"])["published"]
            parent_agent=next(r for r in parent["rows"] if r["kind"]=="Managed Agent")
            parent_binding="workflow:"+child["id"]+"@"+pinned
            parent_agent["toolArguments"]={parent_binding:next(iter(parent_agent["toolArguments"].values()))}
            parent_agent["tools"]=[parent_binding]
            publish_typed(parent)
            collection = json.loads((typed_examples / "collection-review.json").read_text())
            publish_typed(collection)
            multi = json.loads((typed_examples / "governed-reviews.json").read_text())
            agent = next(r for r in multi["rows"] if r["kind"]=="Managed Agent")
            pins = {key: key.split("@")[0] + "@" + rpc("workflow/manage/get", id=key.split(":")[1].split("@")[0])["published"] for key in agent["tools"]}
            agent["tools"] = list(pins.values())
            agent["toolArguments"] = {pins[key]: args for key, args in agent["toolArguments"].items()}
            invalid = json.loads(json.dumps(multi))
            invalid["id"] = "invalid-owned-argument"
            next(r for r in invalid["rows"] if r["kind"]=="Managed Agent")["toolArguments"][agent["tools"][1]]["collection"] = {"kind":"literal","value":42}
            saved = rpc("workflow/manage/save", id=invalid["id"], revision=0, design=invalid)
            assert any("collection" in error for error in rpc("workflow/manage/check", id=invalid["id"], revision=saved["revision"])["errors"])
            both = json.loads(json.dumps(multi))
            both["id"] = "both-review-wrappers"
            both["data"]["variables"][0]["initialValue"] = False
            publish_typed(both)
            observed = execute(rpc("session/start", workflow=both["id"])["sessionId"], "proposal")
            from workflow_invocation import finish
            assert finish(rpc, observed["runId"])["result"]["accepted"] is True
            attempt = records(rpc, observed["runId"], "models")[0]["id"]
            functions = {part["text"]: part["data"]["parameters"] for part in rpc(
                "execution/model-evidence", executionId=observed["runId"], invocationId=attempt, direction="request")["value"] if part["role"] == "tool definition"}
            assert functions.keys() == {child["id"], collection["id"]}
            assert all(set(f["properties"]) == set(f["required"]) == {"description"} for f in functions.values())
            # Restrict this visit to the second wrapper. Only that wrapper binds collection.
            agent["inferenceSettings"] = {"tools": {"kind": "literal", "value": agent["tools"][1:]}}
            publish_typed(multi)
            session = rpc("session/start",workflow=multi["id"])["sessionId"]
            rid = rpc("run/submit",sessionId=session,input={"value":"approval"},idempotencyKey="typed-agent-approval")["runId"]
            for _ in range(240):
                pending = [q for q in rpc("interaction/list",runId=rid) if q["state"]=="pending"]
                if pending: break
                time.sleep(.05)
            assert pending, records(rpc, rid, "tools")
            assert "authority" not in pending[0]
            assert "Review approval in engineering?" in json.dumps(pending[0]), pending[0]
            child_edge, = records(rpc,rid,"children")
            assert child_edge["binding"] == agent["tools"][1]
            attempt = records(rpc, rid, "models")[0]["id"]
            declarations = [part for part in rpc("execution/model-evidence", executionId=rid, invocationId=attempt, direction="request")["value"]
                            if part["role"] == "tool definition"]
            declaration, = declarations
            assert declaration["text"] == collection["id"]
            projected = declaration["data"]["parameters"]
            assert set(projected["properties"]) == set(projected["required"]) == {"description"}
            restart()
            assert rpc("interaction/list",runId=rid)[0] == pending[0]
            rpc("interaction/respond",interactionId=pending[0]["interactionId"],response="approve",expectedRevision=1,idempotencyKey="approve")
            for _ in range(240):
                receipt=rpc("run/get",runId=rid)
                if receipt["state"] in ("completed","failed","uncertain"): break
                time.sleep(.05)
            assert receipt["result"] == {"accepted":True,"summary":"engineering: approval","findings":[]}, (receipt,records(rpc, rid, "tools"))

            recovered_edge, = records(rpc,rid,"children")
            assert (recovered_edge["child"], recovered_edge["binding"], recovered_edge["key"]) == (
                child_edge["child"], child_edge["binding"], child_edge["key"])
            effects = records(rpc, child_edge["child"], "tools")
            assert sum(e["status"] == "completed" for e in effects) == 1
            spoof = json.loads(json.dumps(multi))
            spoof["id"] = "reject-collection-override"
            next(r for r in spoof["rows"] if r["kind"]=="Managed Agent")["value"] = {"kind":"literal","value":json.dumps({"description":"proposal","collection":"other"})}
            publish_typed(spoof)
            refused = execute(rpc("session/start", workflow=spoof["id"])["sessionId"], "override")
            assert refused["state"] == "failed" and not records(rpc,refused["runId"],"children")
            bypass = json.loads(json.dumps(parent))
            bypass["id"] = "approval-optional-off"
            bypass["data"]["variables"][0]["initialValue"] = False
            publish_typed(bypass)
            sid = rpc("session/start", workflow=bypass["id"])["sessionId"]
            rid = rpc(
                "run/submit",
                sessionId=sid,
                input={"value": "optional"},
                idempotencyKey="policy-off",
            )["runId"]
            for _ in range(240):
                receipt = rpc("run/get", runId=rid)
                if receipt["state"] in ("completed", "failed", "uncertain"):
                    break
                time.sleep(0.05)
            assert (
                not rpc("interaction/list", runId=rid)
                and receipt["result"]["summary"] == "optional"
            ), receipt
            # The fixture model attempts to supply a field owned by the workflow.
            parent["id"] = "reject-policy-override"
            next(r for r in parent["rows"] if r["kind"]=="Managed Agent")["value"] = {
                "kind": "literal",
                "value": json.dumps({"description": "spoof", "requireApproval": False}),
            }
            publish_typed(parent)
            denied = execute(
                rpc("session/start", workflow=parent["id"])["sessionId"], "operation"
            )
            assert denied["state"] == "failed" and not rpc(
                "interaction/list", runId=denied["runId"]
            ), denied
            assert not any(e["dispatched"] for e in records(rpc, denied["runId"], "tools"))
        for name, tool, payload, agent in [
            ("calculation", "calculate_statistics", {"values": [2, 3, 10]}, False),
            ("agent-calculation", "calculate_statistics", {"values": [2, 3, 10]}, True),
            ("word-count", "count_words", {"text": "one two three"}, False),
        ]:
            from workflow_invocation import typed_graph, ret, ref
            descriptor=next(t["capabilities"] for t in info["toolDescriptors"] if t["id"]==tool)
            output=descriptor["outputSchema"]
            input_schema={"type":"string"} if agent else descriptor["inputSchema"]
            result_port = "done" if agent else "Done"
            activity = dict(id="work",title="Calculate",text="", kind="Managed Agent" if agent else kind,
                value=ref("ports.entry.done"),routes=[dict(id=result_port,label="Done",to="ret")])
            if agent:
                activity.update(tools=[tool], model="default")
                if live_model:
                    activity.update(provider="local",model=live_model,maxOutputTokens=512,
                        value={"kind":"template","value":"Use calculate_statistics. Report the mean and median. {{input}}"})
            else: activity["configuration"]={"tool":tool}
            design=typed_graph(name,[activity,ret("ret","ports.work."+result_port)], {"type":"string"} if agent else output)
            design["callable"]["input"]["contract"]=input_schema
            publish_typed(design)
            result=execute(rpc("session/start",workflow=name)["sessionId"],json.dumps(payload) if agent else payload)
            assert result["state"] == "completed", (result, records(rpc, result["runId"], "tools"))
            if live_model and agent:
                trace = records(rpc, result["runId"], "tools")
                assert any(
                    e["status"] == "completed" and e.get("tool") == tool for e in trace
                ), trace
                print(
                    json.dumps(
                        {
                            "model": live_model,
                            "result": result["result"],
                            "usage": rpc("usage/get", runId=result["runId"]),
                        },
                        indent=2,
                    )
                )
                continue
            value = json.loads(result["result"]) if agent else result["result"]
            if tool == "count_words":
                assert value["stdout"].strip() == "3", value
            else:
                assert value == {"mean": 5, "median": 3}, value
            if name == "calculation":
                with restricted() as other:
                    denied = execute(
                        request(other, "session/start", {"workflow": name})["sessionId"], payload, other
                    )
                    assert denied["state"] == "failed", denied

        def test_tool(name, arguments, workspace_id="lab"):
            session = rpc("workflow/manage/tool-test-session", tool=name, workspaceId=workspace_id)
            assert session["workspaceId"] == workspace_id
            return execute(session["sessionId"], arguments)

        if not live_model:
            failed = test_tool("invalid_review", {"description": "invalid result"})
            assert failed["state"] == "failed", failed
            for caller in ("typed-direct", "typed-agent"):
                graph=json.loads((typed_examples / "recover-review.json").read_text())
                graph["id"]=caller
                activity=graph["rows"][1]
                activity["configuration"]["tool"]="invalid_review"
                if caller.endswith("agent"):
                    activity.update(kind="Managed Agent",model="default",tools=["invalid_review"],
                        value={"kind":"literal","value":json.dumps({"description":"invalid result"})})
                    activity.pop("configuration")
                    activity["routes"]=[dict(id="done",label="Done",to="ret")]
                    graph["rows"]=[graph["rows"][0],activity,ret("ret","ports.review.done")]
                publish_typed(graph)
                failed=execute(rpc("session/start",workflow=caller)["sessionId"], "invalid result")
                trace=records(rpc, failed["runId"], "tools")
                assert any(e["status"]=="failed" for e in trace) and not any(e["status"]=="completed" for e in trace),(caller,trace)
                if caller=="typed-direct":
                    assert failed["state"]=="completed" and failed["result"]=="Review failed (tool_output_invalid): The tool returned a value incompatible with its output contract.",failed
        if not live_model:
            cases = [
                ("string", {"type": "string"}, '[1,"2"]'),
                ("int", {"type": "integer"}, 42),
                ("bool", {"type": "boolean"}, False),
                ("null", {"type": ["integer", "null"]}, None),
                ("array", {"type": "array", "items": {"type": "integer"}}, [1, 2]),
                (
                    "object",
                    {
                        "type": "object",
                        "properties": {"input": {"type": "string"}},
                        "required": ["input"],
                        "additionalProperties": False,
                    },
                    {"input": "{json}"},
                ),
            ]
            for suffix, schema, value in cases:
                from workflow_invocation import caller, finish
                child=typed_graph("echo-"+suffix,[ret("ret","ports.entry.done")],schema)
                child["callable"]["input"]["contract"]=schema
                publish_typed(child)
                target="workflow:"+child["id"]+"@"+rpc("workflow/manage/get",id=child["id"])["published"]
                envelope=value if suffix=="object" else {"input":value}
                for mechanism in ("Call workflow","Intelligent Dispatch","Managed Agent"):
                    call,returns=caller(rpc,"invoke",mechanism,target)
                    call["value"]={"kind":"literal","value":value if mechanism=="Call workflow" else
                        value if suffix=="string" else value["input"] if suffix=="object" else json.dumps(envelope)}
                    graph=typed_graph("roundtrip-"+mechanism.lower().replace(" ","-")+"-"+suffix,[call,*returns],schema)
                    graph["callable"]["input"]["contract"]={"type":"null"}
                    if mechanism=="Managed Agent": graph["callable"]["outcomes"][0]["schema"]={"type":"string"}
                    publish_typed(graph)
                    rid=rpc("run/submit",workflow=graph["id"],input={"value":None},idempotencyKey=graph["id"])["runId"]
                    result=finish(rpc,rid)
                    logical=json.loads(result["result"])["value"] if mechanism=="Managed Agent" else result["result"]
                    assert type(logical) is type(value) and logical==value,(suffix,mechanism,result)
                    if mechanism!="Intelligent Dispatch": continue
                    infer=graph
                    if suffix=="string" and simulator is not None:
                        for model,expected in [("ordinary-text",None),("ordinary-json",None),("multiple-calls",None),("unselected-call",None)]:
                            probe=json.loads(json.dumps(infer)); probe["id"]=model
                            node=next(r for r in probe["rows"] if r["id"]=="invoke")
                            node.update(provider="local",model=model)
                            publish_typed(probe)
                            rid=rpc("run/submit",workflow=model,input={"value":None},idempotencyKey=model)["runId"]
                            result=finish(rpc,rid,"completed" if expected is not None else "failed")
                            assert result["state"]=="failed",result
                            assert not records(rpc,rid,"children")
                            assert simulator.models[-1]==model
                    if suffix=="object":
                        invalid=json.loads(json.dumps(infer));invalid["id"]="incompatible-inference-port"
                        invalid["callable"]["outcomes"][0]["schema"]={"type":"boolean"}
                        revision=rpc("workflow/manage/save",id=invalid["id"],revision=0,design=invalid)["revision"]
                        assert any("incompatible" in issue for issue in rpc("workflow/manage/check",id=invalid["id"],revision=revision)["errors"])
        if simulator is not None:
            selection = json.loads((typed_examples / "dynamic-model.json").read_text())
            selection["rows"][1]["responseSchema"] = {
                "type": "string",
                "enum": ["routine", "complex"],
            }
            publish_typed(selection)
            session = rpc("session/start", workflow=selection["id"])["sessionId"]
            resolved = execute(session, "classify")
            assert resolved["result"] == "Recorded", resolved
            assert simulator.models[-2:] == ["classifier", "deep-model"], (
                simulator.models[-2:]
            )
            assert execute(session, "simple task")["result"] == "Recorded"
            assert simulator.models[-2:] == ["classifier", "fast-model"]
            # Dynamic identifiers are rechecked against the restricted instance grants before HTTP dispatch.
            only_agent = json.loads(json.dumps(selection))
            only_agent.update(
                id="dynamic-denied",
                start="task",
                rows=[r for r in only_agent["rows"] if r["id"] in ("task", "answer", "return-answer-done")],
            )
            only_agent["rows"][0]["routes"][0]["to"] = "answer"
            only_agent["data"]["variables"][1]["initialValue"] = "fast-model"
            publish_typed(only_agent)
            with restricted() as connection:
                sid = request(
                    connection, "session/start", {"workflow": only_agent["id"]}
                )["sessionId"]
                count = len(simulator.models)
                assert execute(sid, "denied", connection)["state"] == "failed"
                assert len(simulator.models) == count
            only_agent["id"] = "dynamic-unavailable"
            only_agent["data"]["variables"][0]["initialValue"] = "missing-provider"
            publish_typed(only_agent)
            sid = rpc("session/start", workflow=only_agent["id"])["sessionId"]
            count = len(simulator.models)
            assert (
                execute(sid, "missing")["state"] == "failed"
                and len(simulator.models) == count
            )
            only_agent["data"]["variables"][0]["initialValue"] = "local"
            rejected = json.loads(json.dumps(only_agent))
            rejected["id"] = "dynamic-reject-reasoningEffort"
            answer = next(r for r in rejected["rows"] if r["id"] == "answer")
            answer["inferenceSettings"]["reasoningEffort"] = {"kind": "literal", "value": "high"}
            publish_typed(rejected)
            sid = rpc("session/start", workflow=rejected["id"])["sessionId"]
            denied = execute(sid, "unsupported")
            assert denied["state"] == "failed" and len(simulator.models) == count, denied

            bounded = json.loads(json.dumps(only_agent))
            bounded["id"] = "dynamic-output-limit"
            answer = next(r for r in bounded["rows"] if r["id"] == "answer")
            answer["inferenceSettings"]["maxOutputTokens"] = {"kind": "literal", "value": 32768}
            publish_typed(bounded)
            sid = rpc("session/start", workflow=bounded["id"])["sessionId"]
            assert execute(sid, "explicit limit")["state"] == "completed"
            assert len(simulator.models) == count + 1 and simulator.output_limit == 32768

            for name, literal in [
                ("temperature", 3),
                ("reasoningEffort", "unknown"),
                ("maxOutputTokens", 0),
                ("contextBytes", 32),
            ]:
                broken = json.loads(json.dumps(only_agent))
                broken["id"] = "invalid-setting-" + name
                next(r for r in broken["rows"] if r["id"]=="answer")["inferenceSettings"][name] = {
                    "kind": "literal",
                    "value": literal,
                }
                saved = rpc(
                    "workflow/manage/save", id=broken["id"], revision=0, design=broken
                )
                assert rpc("workflow/manage/check",id=broken["id"],revision=saved["revision"])["errors"]
            stream_row=dict(id="stream",title="Streaming reply",kind="Managed Inference",provider="local",model="fixture",streamResponse=True,
                text="",value=ref("ports.entry.done"),routes=[dict(id="done",label="Response",to="ret"),dict(id="operational",label="Propagate",to="op")])
            design=typed_graph("stream-check",[stream_row,ret("ret","ports.stream.done"),ret("op")])
            saved = rpc("workflow/manage/save", id=design["id"], revision=0, design=design)
            rpc("workflow/manage/publish", id=design["id"], revision=saved["revision"])
            run = rpc(
                "run/submit", workflow=design["id"], input={"value": "Hello"}, idempotencyKey="preview"
            )["runId"]
            stream_request = urllib.request.Request(
                f"http://127.0.0.1:{port}/v1/executions/{run}/changes",
                headers={"Authorization": "Bearer " + token},
            )
            with urllib.request.urlopen(stream_request, timeout=12) as response:
                chunks = []
                for line in response:
                    chunks.append(line.decode())
                    if line.startswith(b"data: ") and json.loads(line[6:]).get("status") == "completed": break
                events = "".join(chunks)
            final = rpc("run/get", runId=run)
            assert (
                final["state"] == "completed"
                and final["result"] == "Hello world"
                and '"text":"Hello"' in events
            ), (final, events[-2000:])
            usage = rpc("usage/get", runId=run)
            assert usage["calls"] == 1 and usage["reportedOutput"] == 2 and usage["unsettled"] == 0, usage
            assert "assistant.preview" not in json.dumps(records(rpc, run))
            history_row=dict(id="history",title="History",kind="Managed Agent",provider="local",model="fixture",history=True,contextBytes=3200,
                text="",value=ref("ports.entry.done"),routes=[dict(id="done",label="Done",to="ret")])
            graph=typed_graph("history-check",[history_row,ret("ret","ports.history.done")])
            draft = rpc("workflow/manage/save", id=graph["id"], revision=0, design=graph)
            rpc("workflow/manage/publish", id=graph["id"], revision=draft["revision"])
            session = rpc("session/start", workflow=graph["id"])["sessionId"]
            compacted = False
            for i in range(5):
                result = execute(session, json.dumps({"message": f"turn-{i} " + "x" * 650}))
                assert result["state"] == "completed", result
                for occurrence in records(rpc, result["runId"]):
                    compaction = (occurrence["provenance"] or {}).get("compaction")
                    if compaction:
                        compacted = True
                        assert compaction["beforeBytes"] > 3200 >= compaction["afterBytes"]
            final_messages = json.dumps(simulator.messages[-1])
            assert (
                compacted
                and "turn-0" in final_messages
                and "turn-4" in final_messages
                and "turn-1" not in final_messages
            )

        examples = ["statistics", "independent-review"]
        if native:
            examples.extend(["reviewed-workspace-iteration", "reviewed-workspace"])
        for example in examples:
            graph = json.loads((ROOT / f"examples/tool-platform/workflows/{example}.json").read_text())
            if example == "reviewed-workspace-iteration":
                next(r for r in graph["rows"] if r["kind"]=="Call workflow")["tools"]=["workflow:independent-review@"+child_version]
            if example == "reviewed-workspace":
                next(r for r in graph["rows"] if r["kind"]=="Loop")["tools"]=["workflow:reviewed-workspace-iteration@"+iteration_version]
            saved = rpc("workflow/manage/save", id=example, revision=0, design=graph)
            assert not (
                issues := rpc("workflow/manage/check", id=example, revision=saved["revision"])["errors"]
            ), issues
            published = rpc("workflow/manage/publish", id=example, revision=saved["revision"])
            if example == "independent-review":
                child_version = published["basis"]
            if example == "reviewed-workspace-iteration":
                iteration_version = published["basis"]

        if live_model:
            graph = json.loads(
                (ROOT / "examples/tool-platform/workflows/workspace-assistant.json").read_text()
            )
            graph["rows"][1]["model"] = live_model
            name = graph["id"]
            saved = rpc("workflow/manage/save", id=name, revision=0, design=graph)
            rpc("workflow/manage/publish", id=name, revision=saved["revision"])
            session = rpc("session/start", workflow=name, workspaceId="lab")["sessionId"]
            task = "Fix the incorrect average in src/report.py. Inspect the file, patch it, and read the changed file to confirm the fix."
            started = time.monotonic()
            run = rpc("run/submit", sessionId=session, input={"value": task}, idempotencyKey=session)[
                "runId"
            ]
            for _ in range(3600):
                result = rpc("run/get", runId=run)
                if result["state"] not in ("running", "queued", "resuming"):
                    break
                time.sleep(0.1)
            trace = records(rpc, run, "tools")
            assert "sum(values) / len(values)" in (workspace / "src/report.py").read_text()
            assert (workspace / "notes.txt").read_bytes() == (
                ROOT / "examples/tool-platform/fixture/notes.txt"
            ).read_bytes()
            assert result["state"] == "completed" and any(
                e["status"] == "completed" and e.get("tool") == "workspace_patch"
                for e in trace
            ), (
                result["state"],
                [(e["status"], e.get("tool")) for e in trace],
            )
            print(
                json.dumps(
                    {
                        "task": "workspace repair",
                        "model": live_model,
                        "state": result["state"],
                        "reason": result.get("reason"),
                        "durationSeconds": round(time.monotonic() - started, 2),
                        "usage": rpc("usage/get", runId=run),
                        "calls": [e.get("tool") for e in trace if e["dispatched"]],
                        "fixed": (workspace / "src/report.py").read_text()
                        != (ROOT / "examples/tool-platform/fixture/src/report.py").read_text(),
                    },
                    indent=2,
                ),
                flush=True,
            )
            # Exercise a separate conversational workflow with read-only capabilities.
            inspection = json.loads(
                (ROOT / "examples/tool-platform/workflows/workspace-assistant.json").read_text()
            )
            inspection["id"] = "inspect-workspace"
            inspect_row = inspection["rows"][1]
            inspect_row.update(model=live_model, tools=["workspace_read"], skills=[], history=True)
            saved = rpc("workflow/manage/save", id=inspection["id"], revision=0, design=inspection)
            rpc("workflow/manage/publish", id=inspection["id"], revision=saved["revision"])
            inspection_session = rpc("session/start", workflow=inspection["id"], workspaceId="lab")[
                "sessionId"
            ]

            def conversation(prompt):
                rid = rpc(
                    "run/submit",
                    sessionId=inspection_session,
                    input={"value": prompt},
                    idempotencyKey=secrets.token_hex(12),
                )["runId"]
                for _ in range(1200):
                    reply = rpc("run/get", runId=rid)
                    if reply["state"] not in ("queued", "resuming", "running"):
                        assert reply["state"] == "completed", reply
                        return reply
                    time.sleep(0.1)
                raise AssertionError("Live conversation timed out")

            unchanged = (workspace / "src/report.py").read_bytes()
            answer = conversation(
                "Use workspace_read with path src/report.py, start 1, count 8. Explain the function briefly. Remember my project label: violet-lantern."
            )
            assert any(
                e["status"] == "completed" and e.get("tool") == "workspace_read"
                for e in records(rpc, answer["runId"], "tools")
            )
            assert (workspace / "src/report.py").read_bytes() == unchanged
            print(
                json.dumps(
                    {
                        "task": "inspection",
                        "result": answer["result"],
                        "usage": rpc("usage/get", runId=answer["runId"]),
                    }
                ),
                flush=True,
            )
            shutil.copyfile(
                ROOT / "examples/tool-platform/fixture/src/report.py", workspace / "src/report.py"
            )
        # Exercise the shipped file-processing design through normal publication and binding.
        processing = json.loads((ROOT / "examples/tool-platform/workflows/file-processing.json").read_text())
        saved = rpc("workflow/manage/save", id=processing["id"], revision=0, design=processing)
        rpc("workflow/manage/publish", id=processing["id"], revision=saved["revision"])
        fs_session = rpc("session/start", workflow=processing["id"], workspaceId="lab")["sessionId"]
        file_run = rpc(
            "run/submit", sessionId=fs_session, input={"value": "notes.txt"}, idempotencyKey=fs_session
        )["runId"]
        for _ in range(200):
            observation = rpc("run/get", runId=file_run)
            if observation["state"] not in ("queued", "running", "resuming"):
                break
            time.sleep(0.05)
        expected_words = len((workspace / "notes.txt").read_text().split())
        assert (
            observation["state"] == "completed"
            and int(observation["result"]) == expected_words
        ), observation
        # This instance can select the workspace and the patch tool but lacks its write capability.
        with restricted() as read_only:
            descriptor=next(t["capabilities"] for t in info["toolDescriptors"] if t["id"]=="workspace_patch")
            patch=dict(id="patch",title="Patch",kind=kind,text="",value=ref("ports.entry.done"),configuration={"tool":"workspace_patch"},routes=[dict(id="Done",label="Done",to="ret")])
            design=typed_graph("readonly-check",[patch,ret("ret","ports.patch.Done")],descriptor["outputSchema"])
            design["callable"]["input"]["contract"]=descriptor["inputSchema"]
            saved = rpc("workflow/manage/save", id=design["id"], revision=0, design=design)
            rpc("workflow/manage/publish", id=design["id"], revision=saved["revision"])
            readonly_session = request(
                read_only, "session/start", {"workflow": design["id"], "workspaceId": "lab"}
            )["sessionId"]
            original_note = (workspace / "notes.txt").read_bytes()
            denied = execute(
                readonly_session,
                {"path": "notes.txt", "expected": "Analyst", "replacement": "Changed"},
                read_only,
            )
            assert denied["state"] == "failed" and (workspace / "notes.txt").read_bytes() == original_note
        try:
            test_tool("calculate_statistics", {"values": ["wrong type"]})
            raise AssertionError("Invalid numeric argument was admitted")
        except ValueError as error:
            assert "Expected number" in str(error), error
        result = test_tool(
            "workspace_patch",
            {
                "path": "src/report.py",
                "expected": "return sum(values)",
                "replacement": "return sum(values) / len(values)",
            },
        )
        assert result["state"] == "completed", result
        assert (workspace / "notes.txt").read_text() == (
            ROOT / "examples/tool-platform/fixture/notes.txt"
        ).read_text()
        assert (
            test_tool(
                "workspace_patch", {"path": "src/report.py", "expected": "unknown target", "replacement": ""}
            )["state"]
            == "failed"
        )
        large = workspace / "large.txt"
        large.write_bytes(b"x" * ((1 << 20) + 1))
        try:
            result = test_tool("workspace_search", {"query": "sum(values)"})["result"]
            assert result["truncated"] and any(
                match.startswith("src/report.py:") for match in result["matches"]
            ), result
        finally:
            large.unlink()
        protected = directory / "outside"
        protected.write_text("private")
        (workspace / "linked").symlink_to(protected)
        os.link(protected, workspace / "hardlink")
        for path in ("../outside", "linked", "hardlink", "missing.txt", str(protected)):
            result = test_tool("workspace_read", {"path": path, "start": 1, "count": 1})
            assert result["state"] == "failed", (path, result["state"])
        def publish(design):
            saved = rpc("workflow/manage/save", id=design["id"], revision=0, design=design)
            return rpc("workflow/manage/publish", id=design["id"], revision=saved["revision"])["basis"]

        wrapped=dict(id="work",title="Invoke",kind=kind,text="",configuration={"tool":"approved_count"},
            value={"kind":"object","properties":{"text":ref("ports.entry.done")}},routes=[dict(id="Done",label="Done",to="ret")])
        child_version=publish(typed_graph("approval-wrapper",[wrapped,ret("ret","ports.work.Done.stdout")],grants=["tool/approved_count"]))
        parent=dict(id="work",title="Request a count",kind="Managed Agent",text="",model="default",tools=["workflow:approval-wrapper@"+child_version],
            value=ref("ports.entry.done"),routes=[dict(id="done",label="Done",to="ret")])
        if live_model:
            parent.update(provider="local",model=live_model,maxOutputTokens=512,
                value={"kind":"template","value":"Call the approved word-count workflow with exactly this input, then report its numeric result: {{input}}"})
        publish(typed_graph("agent-approval",[parent,ret("ret","ports.work.done")]))
        rid = rpc(
            "run/submit",
            workflow="agent-approval",
            input={"value": "one two"},
            idempotencyKey="agent-approval",
        )["runId"]
        for _ in range(2400 if live_model else 200):
            decisions = rpc("interaction/list", runId=rid)
            if decisions:
                break
            time.sleep(0.05)
        assert decisions and decisions[0]["runId"] != rid and decisions[0]["kind"] == "confirm", (
            decisions
        )
        decision = decisions[0]
        rpc(
            "interaction/respond",
            interactionId=decision["interactionId"],
            expectedRevision=decision["revision"],
            response="approve",
            idempotencyKey="one-approval",
        )
        for _ in range(2400 if live_model else 200):
            approved = rpc("run/get", runId=rid)
            if approved["state"] in ("completed", "failed", "uncertain"):
                break
            time.sleep(0.05)
        assert (
            approved["state"] == "completed"
            and json.loads(records(rpc,rid,"children")[0]["output"]).strip() == "2"
        ), approved
        if live_model:
            print(
                json.dumps(
                    {
                        "task": "approve once",
                        "result": approved["result"],
                        "usage": rpc("usage/get", runId=rid),
                    }
                ),
                flush=True,
            )
        else:
            assert json.loads(approved["result"])["value"].strip() == "2", approved

        if simulator is not None:
            custom=dict(id='work',title='Explicit approved calls',kind='Custom Agent',text='',provider='local',model='custom-approvals',tools=['approved_count'],
                value={'kind':'literal','value':{'messages':[{'role':'user','content':[{'kind':'text','text':'Count twice with approval'}]}]}},
                routes=[dict(id='done',label='Done',to='ret')])
            publish(typed_graph('custom-direct-approval',[custom,ret('ret','ports.work.done.response.text')]))
            rid=rpc('run/submit',workflow='custom-direct-approval',input={'value':'ignored'},idempotencyKey='custom-direct')['runId']
            identities=[]
            for step in range(2):
                for _ in range(240):
                    questions=[q for q in rpc('interaction/list',runId=rid) if q['state']=='pending']
                    if questions:break
                    time.sleep(.05)
                assert len(questions)==1,(questions,rpc('run/get',runId=rid))
                question=questions[0];assert question['interactionId'] not in identities
                identities.append(question['interactionId'])
                if step==1:
                    restart()
                    restored=next(q for q in rpc('interaction/list',runId=rid) if q['state']=='pending')
                    assert restored['interactionId']==question['interactionId']
                rpc('interaction/respond',interactionId=question['interactionId'],expectedRevision=question['revision'],response='approve',idempotencyKey='custom-approve-'+str(step))
            from workflow_invocation import finish
            assert finish(rpc,rid)['result']=='Recorded'
            assert rpc('usage/get',runId=rid)['calls']==3
            operations=records(rpc,rid,'tools')
            assert len(operations)==2 and all(t['status']=='completed' for t in operations),operations
            print('Custom Agent repeated direct tool approvals, restart and exactly two operations passed',flush=True)

        for answer in ("reject", "approve"):
            pending = test_tool("approved_count", {"text": "one two"})
            assert pending["state"] == "suspended", pending
            if answer == "approve":
                restart()
            decision = rpc("interaction/list", runId=pending["runId"])[0]
            assert decision["kind"] == "confirm" and "one two" in decision["description"], decision
            rpc(
                "interaction/respond",
                interactionId=decision["interactionId"],
                expectedRevision=decision["revision"],
                response=answer,
                idempotencyKey=secrets.token_hex(12),
            )
            for _ in range(100):
                result = rpc("run/get", runId=pending["runId"])
                if result["state"] in ("completed", "failed", "uncertain"):
                    break
                time.sleep(0.05)
            assert result["state"] == ("completed" if answer == "approve" else "failed"), result
        # Stop after dispatch. Recovery must never repeat the operation.
        for typed_failure_edge in (False, True):
            if typed_failure_edge:
                work=dict(id="work",title="Work",kind=kind,text="",configuration={"tool":"approved_wait"},value={"kind":"literal","value":{"text":""}},
                    routes=[dict(id="Done",label="Done",to="ret"),dict(id="operational",label="Recover",to="recover")])
                success=ret("ret","ports.work.Done.stdout")
                recovery=dict(id="recover",title="Recovery must not handle uncertainty",kind="Format text",text="",
                    value={"kind":"template","value":"unused"},recoveryInput={"kind":"template","value":"{{error.code}}"},routes=[dict(id="done",label="Done",to="recovered")])
                graph=typed_graph("uncertain-with-handler",[work,success,recovery,ret("recovered","ports.recover.done")])
                graph["callable"]["input"]["contract"]={"type":"null"}
                publish_typed(graph)
                rid=rpc("run/submit",workflow=graph["id"],input={"value":None},idempotencyKey="uncertain-edge")["runId"]
                for _ in range(200):
                    if rpc("run/get", runId=rid)["state"] == "suspended":
                        break
                    time.sleep(0.05)
            else:
                interrupted = test_tool("approved_wait", {"text": ""})
                rid = interrupted["runId"]
            request_item = rpc("interaction/list", runId=rid)[0]
            response = dict(
                interactionId=request_item["interactionId"],
                expectedRevision=request_item["revision"],
                response="approve",
                idempotencyKey="approve-once-" + str(typed_failure_edge),
            )
            rpc("interaction/respond", **response)
            for _ in range(150):
                if any(
                    e["approved"] and e["dispatched"]
                    for e in records(rpc, rid, "tools")
                ):
                    break
                time.sleep(0.02)
            else:
                raise AssertionError("Approval consumption was not observed")
            restart()
            for _ in range(100):
                recovered = rpc("run/get", runId=rid)
                if recovered["state"] in (
                    "uncertain",
                    "completed",
                    "interrupted",
                    "failed",
                ):
                    break
                time.sleep(0.05)
            assert recovered["state"] == "uncertain", (
                recovered,
                records(rpc, rid, "tools")[-5:],
            )
            rpc("interaction/respond", **response)
            events = records(rpc, rid, "tools")
            assert (
                sum(e["approved"] for e in events) == 1
                and len(events) == 1
            ), events
        waiting = test_tool("approved_count", {"text": "cannot run after expiry"})
        decision = rpc("interaction/list", runId=waiting["runId"])[0]
        with sqlite3.connect(directory / "state/orux.db") as ledger:
            ledger.execute(
                "UPDATE block_questions SET expires='2000-01-01T00:00:00Z' WHERE id=?",
                (decision["interactionId"],),
            )
        try:
            rpc(
                "interaction/respond",
                interactionId=decision["interactionId"],
                expectedRevision=1,
                response="approve",
                idempotencyKey="expired",
            )
        except ValueError as error:
            assert "interaction_closed_or_stale" in str(error), error
        else:
            raise AssertionError("Expired approval was accepted")
        assert not any(e["dispatched"] for e in records(rpc, waiting["runId"], "tools"))
        if live_model:
            assert rpc("session/get", sessionId=inspection_session)["workspaceId"] == "lab"
            answer = conversation("What was my project label? Give just the label.")
            assert "violet-lantern" in answer["result"].lower(), answer
            print(
                json.dumps(
                    {
                        "task": "session continuation after restart",
                        "result": answer["result"],
                        "usage": rpc("usage/get", runId=answer["runId"]),
                    }
                ),
                flush=True,
            )
        ws.close()
    finally:
        if "ws" in locals():
            ws.close()
        proc.terminate()
        proc.wait(timeout=15)


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as root:
        if model := os.getenv("ORUX_QUALIFY_OLLAMA_MODEL"):
            exercise(Path(root), model)
        else:
            with ThreadingHTTPServer(("127.0.0.1", 0), ContextFixture) as simulator:
                simulator.messages = []
                threading.Thread(target=simulator.serve_forever, daemon=True).start()
                try:
                    exercise(Path(root), simulator=simulator)
                finally:
                    simulator.shutdown()
    print("Registered tool journeys passed.")
