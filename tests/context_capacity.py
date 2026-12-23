"""Capacity at real RPC, callable, session, native bookmark and SDK boundaries."""
import json
import tempfile
import urllib.request
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from threading import Thread

from record_queries import records
from workflow_context import context, graph, provider_replacement
from workflow_invocation import caller, finish, host, publish, ref, ret, route, row, typed_graph, waiting

CONTEXT = {"type": "context"}


def workflow(name, rows):
    design = typed_graph(name, rows, CONTEXT)
    design["callable"]["input"]["contract"] = CONTEXT
    return design


def durable(state):
    value = context("x" * 280000)
    value["messages"] += context("small")["messages"]
    with host(state, True) as api:
        policy = api("initialize")["capacity"]
        assert policy["transportBytes"] > policy["envelopeBytes"] > policy["contextBytes"]
        session = api("session/start")["sessionId"]
        writer = dict(row("write", "Set variable", "", [route("done", "Done", "ask")]),
                      variable="history", variableScope="session", op="set", value=ref("ports.entry.done"))
        ask = row("ask", "Text input", "Continue?", [route("done", "Done", "ret")])
        child = workflow("large-child", [writer, ask, ret("ret", "vars.session.history")])
        child["data"]["variables"] = [dict(name="history", scope="session", schema=CONTEXT, initialValue=context("initial"))]
        binding = "workflow:large-child@" + publish(api, child)["basis"]
        call, returns = caller(api, "call", "Call workflow", binding)
        publish(api, workflow("large-parent", [call, *returns]))
        submit = dict(sessionId=session, workflow="large-parent", input={"value": value}, idempotencyKey="big")
        request = urllib.request.Request(api.base + "/v1/runs", data=json.dumps(submit).encode(),
            headers={"Authorization": "Bearer " + api.token, "Content-Type": "application/json"})
        with urllib.request.urlopen(request) as reply:
            rid = json.load(reply)["runId"]
        question = waiting(api, rid)
    with host(state, True) as api:
        assert waiting(api, rid)["interactionId"] == question["interactionId"]
        api("interaction/respond", interactionId=question["interactionId"], expectedRevision=1,
            response="yes", idempotencyKey="continue")
        assert finish(api, rid)["result"] == value
        occurrences = records(api, rid)
        entry = next(item for item in occurrences if item["activityId"] == "entry")
        evidence = api("execution/value-evidence", executionId=rid, occurrenceId=entry["id"],
                       direction="output", portId="done")
        assert evidence["availability"] == "truncated" and evidence["value"] is None
        turn = api("session/transcript", sessionId=session)[-1]
        assert turn["resultOmitted"] and len(turn["prompt"]) < 100
        summary = next(run for run in api("run/list") if run["runId"] == rid)
        assert summary["resultOmitted"] and summary["result"] is None
        select = dict(row("select", "Select Context", "", [route("done", "Done", "ret")]),
                      value=dict(kind="object", properties=dict(context=ref("vars.session.history"),
                                 indices=dict(kind="literal", value=[1]))))
        reader = workflow("read-history", [ask, select, ret("ret", "ports.select.done")])
        reader["rows"][1] = row("ask", "Text input", "Read?", [route("done", "Done", "select")])
        reader["data"] = child["data"]
        publish(api, reader)
        rid = api("run/submit", workflow="read-history", sessionId=session,
                  input={"value": value}, idempotencyKey="read")["runId"]
        question = waiting(api, rid)
    with host(state, True, configuration={"ORUX_CONTEXT_BYTES": "32768"}) as api:
        api("interaction/respond", interactionId=question["interactionId"], expectedRevision=1,
            response="yes", idempotencyKey="read-again")
        assert finish(api, rid)["result"] == context("small")
        try:
            api("run/submit", workflow="read-history", input={"value": context("y" * 40000)}, idempotencyKey="reject")
        except ValueError as error:
            assert "32768" in str(error), error
        else:
            raise AssertionError("Oversized Context accepted")


def provider(state):
    attempts = []

    class Provider(BaseHTTPRequestHandler):
        def log_message(self, *args):
            pass

        def do_POST(self):
            data = json.loads(self.rfile.read(int(self.headers["Content-Length"])))
            model = data["model"]
            attempts.append(model)
            self.send_response(503 if model == "error" else 200)
            if model == "encoded":
                self.send_header("Content-Encoding", "gzip")
            if model == "stream":
                self.send_header("Content-Type", "text/event-stream")
                self.end_headers()
                self.wfile.write(b": " + b"x" * 4096 + b"\n\ndata: [DONE]\n\n")
                return
            self.send_header("Content-Type", "application/json")
            # Leading whitespace is semantically irrelevant. An unbounded SDK
            # would accept this response and report successful usage.
            body = b" " * 4096 + json.dumps(dict(id="r", object="chat.completion", model=model, created=1700000000,
                choices=[dict(index=0, message=dict(role="assistant", content="ok"), finish_reason="stop")],
                usage=dict(prompt_tokens=3, completion_tokens=1, total_tokens=4))).encode()
            if model == "large":
                assert len(data["messages"][0]["content"]) == 80000
                body = body.lstrip()
            if model == "overflow":
                call = dict(id="must-not-run", type="function",
                            function=dict(name=data["tools"][0]["function"]["name"], arguments=json.dumps({"input": "x" * 400})))
                item = json.loads(body)
                item["choices"][0].update(message=dict(role="assistant", tool_calls=[call]), finish_reason="tool_calls")
                body = json.dumps(item).encode()
                assert len(body) < 1024
            if model == "malformed":
                body = b"{"
            if model == "interrupted":
                body = b"{"
                self.send_header("Content-Length", "128")
            if model == "length":
                self.send_header("Content-Length", str(len(body)))
            self.end_headers()
            self.wfile.write(body)

    with ThreadingHTTPServer(("127.0.0.1", 0), Provider) as server:
        Thread(target=server.serve_forever, daemon=True).start()
        profiles = state / "models.json"
        names = ("length", "unknown", "error", "encoded", "malformed", "interrupted", "window")
        profiles.write_text(json.dumps([dict(Id=k, Model=k, Provider="openai", ChatSimulator=True, SimulatorPort=server.server_port,
            Workflows=[k], ContextTokens=300 if k == "window" else None) for k in (*names, "large", "overflow")]))
        limits = state / "limits.json"
        limits.write_text(json.dumps(dict(CumulativeInput=262144)))
        with host(state, True, configuration={"ORUX_LIMITS": str(limits), "ORUX_RESPONSE_BYTES": "1024", "ORUX_MODEL_PROFILES": str(profiles),
                "Connections__local__type": "ollama", "Connections__local__base_url": f"http://127.0.0.1:{server.server_port}/v1"}) as api:
            for name in names:
                publish(api, graph(api, name, "Custom Inference", model=name))
                prompt = "hello " * 300 if name == "window" else "hello"
                rid = api("run/submit", workflow=name, input={"value": context(prompt)}, idempotencyKey=name)["runId"]
                result = finish(api, rid, "failed" if name == "window" else "uncertain")
                if name == "window":
                    assert result["reason"] == "token_window_limit", result
                assert not result.get("result"), result
                if name in ("length", "unknown", "error"):
                    assert result["reason"] == "provider_response_limit", result
                assert api("usage/get", runId=rid)["calls"] == int(name != "window")
            stream = dict(row("stream", "Managed Inference", "", [route("done", "Done", "ret")]),
                          provider="local", model="stream", value=ref("ports.entry.done"), streamResponse=True)
            publish(api, typed_graph("stream", [stream, ret("ret", "ports.stream.done")]))
            rid = api("run/submit", workflow="stream", input={"value": "hello"}, idempotencyKey="stream")["runId"]
            result = finish(api, rid, "uncertain")
            assert result["reason"] == "provider_response_limit", result
            publish(api, graph(api, "large", "Custom Inference", model="large"))
            rid = api("run/submit", workflow="large", input={"value": context("x" * 80000)}, idempotencyKey="large")["runId"]
            assert finish(api, rid)["result"]["messages"][-1]["content"][0]["text"] == "ok"
        with host(state, True, configuration={"ORUX_MODEL_PROFILES": str(profiles), "ORUX_CONTEXT_BYTES": "1024"}) as api:
            child = typed_graph("effect", [ret("ret", "ports.entry.done")])
            binding = "workflow:effect@" + publish(api, child)["basis"]
            publish(api, graph(api, "overflow", "Custom Agent", model="overflow", tools=[binding]))
            rid = api("run/submit", workflow="overflow", input={"value": context("a" * 700)}, idempotencyKey="overflow")["runId"]
            finish(api, rid, "failed")
            assert not records(api, rid, "children")
            assert api("usage/get", runId=rid)["calls"] == 1
        server.shutdown()
        assert attempts == ["length", "unknown", "error", "encoded", "malformed", "interrupted", "stream", "large", "overflow"], attempts


def planning(state):
    requests = []
    ceilings = []
    (state / "models.dev.json").write_text(json.dumps({
        "openai": {"models": {"cached": {"limit": {"context": 16384, "output": 300}},
                               "discovered": {"limit": {"output": 200}}}}
    }))

    class Provider(BaseHTTPRequestHandler):
        def log_message(self, *args):
            pass

        def do_GET(self):
            assert self.path == "/v1/models"
            self.send_response(200)
            self.end_headers()
            self.wfile.write(b'{"data":[{"id":"discovered","max_output_tokens":400}]}')

        def do_POST(self):
            data = json.loads(self.rfile.read(int(self.headers["Content-Length"])))
            ceilings.append(data.get("max_completion_tokens"))
            requests.append(data["messages"])
            completed = sum(m["role"] == "tool" for m in data["messages"])
            message = dict(role="assistant", content="ok")
            if data["model"] == "loops" and completed < 5:
                message = dict(role="assistant", tool_calls=[dict(id="call-" + str(completed), type="function",
                    function=dict(name=data["tools"][0]["function"]["name"], arguments='{"input":"ok"}'))])
            tokens = 500 if data["model"] == "underestimate" else 8
            output = 7000 if data["model"] == "long-answer" else 1
            body = json.dumps(dict(id="r", object="chat.completion", model=data["model"], created=1700000000,
                choices=[dict(index=0, message=message, finish_reason="tool_calls" if "tool_calls" in message else "stop")],
                usage=dict(prompt_tokens=tokens, completion_tokens=output, total_tokens=tokens + output))).encode()
            self.send_response(200)
            self.send_header("Content-Type", "application/json")
            self.send_header("Content-Length", str(len(body)))
            self.end_headers()
            self.wfile.write(body)

    with ThreadingHTTPServer(("127.0.0.1", 0), Provider) as server:
        Thread(target=server.serve_forever, daemon=True).start()
        profiles = state / "models.json"
        settings = dict(inherit={}, narrow=dict(ContextBytes=131072), cap=dict(InputCap=512),
                        cached=dict(OutputCap=500), discovered=dict(OutputCap=500), activity={},
                        underestimate={}, conversation={}, windowed=dict(ContextTokens=512))
        settings["long-answer"] = {}
        profiles.write_text(json.dumps([dict(Id=k, Model=k, Provider="openai", ChatSimulator=True, SimulatorPort=server.server_port,
            Workflows=[k], **v) for k, v in settings.items()]))
        config = {"ORUX_MODEL_PROFILES": str(profiles), "Connections__local__type": "ollama",
                  "Connections__local__base_url": f"http://127.0.0.1:{server.server_port}/v1"}
        with host(state, True, configuration=config) as api:
            assert api("initialize")["inferenceBudget"] == dict(calls=12, cumulativeInput=None,
                cumulativeOutput=None, reuseSettledReservations=True)
            for name in settings:
                if name == "conversation":
                    agent = dict(row("chat", "Managed Agent", "", [route("done", "Done", "ret")]),
                                 model=name, history=True, value=ref("ports.entry.done"))
                    publish(api, typed_graph(name, [agent, ret("ret", "ports.chat.done")]))
                else:
                    options = {"maxOutputTokens": 32768} if name == "activity" else {}
                    publish(api, graph(api, name, "Custom Inference", model=name, **options))
            tool = typed_graph("echo-value", [ret("ret", "ports.entry.done")])
            binding = "workflow:echo-value@" + publish(api, tool)["basis"]
            publish(api, graph(api, "loops", "Custom Agent", provider="local", model="loops", tools=[binding]))
            rid = api("run/submit", workflow="loops", input={"value": context("hello")}, idempotencyKey="loops")["runId"]
            finish(api, rid)
            usage = api("usage/get", runId=rid)
            assert usage["calls"] == 6 and usage["reportedInput"] == 48 and usage["reservedInput"] < 5000, usage
            for name, ceiling in [("named", None), ("explicit", 131072), ("expand", 1048576)]:
                publish(api, graph(api, name, "Custom Inference", provider="local", model="fixture", contextBytes=ceiling))

            def invoke(name, text, success=True, key="", image=False):
                value = context(text)
                if image:
                    value["messages"][0]["content"].append(dict(kind="image", mediaType="image/png", data="YQ=="))
                rid = api("run/submit", workflow=name, input={"value": value}, idempotencyKey=name + key)["runId"]
                finish(api, rid, "completed" if success else "failed")
                usage = api("usage/get", runId=rid)
                assert usage["calls"] == int(success), usage
                return usage

            usage = invoke("long-answer", "hello")
            assert ceilings[-1] is None and usage["reportedOutput"] == 7000
            assert not usage["reservedOutput"] and not usage["unsettled"]
            invoke("cached", "hello")
            invoke("discovered", "hello")
            invoke("activity", "hello")
            assert ceilings[-3:] == [300, 400, 32768], ceilings[-3:]
            usage = invoke("underestimate", "hello")
            assert usage["reservedInput"] < 100 and usage["reportedInput"] == 500 and not usage["unsettled"], usage
            assert invoke("cap", "hello")["reservedInput"] == 512
            invoke("cap", "hello " * 600, False, "long")
            invoke("windowed", "hello", False, "image", True)
            invoke("windowed", "hello " * 500, False, "long")
            usage = invoke("windowed", "hello")
            assert ceilings[-1] == 512 - usage["reservedInput"]
            invoke("inherit", "public int Sum(int a, int b) => a + b;\n" * 2400, key="code")
            invoke("inherit", "x" * 130888, key="near")
            invoke("inherit", "x" * 130889, False, key="over")
            invoke("inherit", "你好世界 👋 Καλημέρα " * 200, key="unicode")
            large = "x" * 150000
            invoke("expand", large, False)
            invoke("inherit", large, False)
            session = api("session/start")["sessionId"]

            def chat(i):
                rid = api("run/submit", workflow="conversation", sessionId=session,
                          input={"value": f"turn-{i} " + "history " * 40}, idempotencyKey="chat-" + str(i))["runId"]
                finish(api, rid)
                return rid

            for i in range(19):
                chat(i)
            assert len(requests[-1]) == 37, len(requests[-1])
            assert all(m["role"] == ("user" if i % 2 == 0 else "assistant") for i, m in enumerate(requests[-1]))
        limits = state / "limits.json"
        limits.write_text(json.dumps(dict(CumulativeOutput=6)))
        with host(state, True, configuration=dict(config, ORUX_LIMITS=str(limits))) as api:
            rid = api("run/submit", workflow="loops", input={"value": context("hello")},
                      idempotencyKey="finite")["runId"]
            finish(api, rid)
            assert ceilings[-6:] == [6, 5, 4, 3, 2, 1], ceilings[-6:]
            assert all(e["outputLimitSource"] == "execution" for e in records(api, rid, "models"))
        limits.write_text(json.dumps(dict(CumulativeOutput=3)))
        with host(state, True, configuration=dict(config, ORUX_LIMITS=str(limits))) as api:
            rid = api("run/submit", workflow="loops", input={"value": context("hello")},
                      idempotencyKey="exhausted")["runId"]
            assert finish(api, rid, "failed")["reason"] == "output_budget_limit"
            assert api("usage/get", runId=rid)["calls"] == 3
        with host(state, True, configuration=dict(config, ORUX_REQUEST_BYTES="262144")) as api:
            for name in ("inherit", "named", "narrow", "explicit"):
                invoke(name, large, name in ("inherit", "named"), "raised")
            chat(19)
            assert len(requests[-1]) == 39
        with host(state, True, configuration=dict(config, ORUX_REQUEST_BYTES="2100", ORUX_CONTEXT_BYTES="3000")) as api:
            rid = chat(20)
            assert 1 < len(requests[-1]) < 39 and len(requests[-1]) % 2 == 1
            assert requests[-1][-1]["content"].startswith("turn-20 ")
            assert any((r["provenance"] or {}).get("compaction") for r in records(api, rid))
            chat(21)
            assert requests[-1][-1]["content"].startswith("turn-21 ")
        server.shutdown()


def management(state):
    with host(state, True, configuration={"ORUX_REQUEST_BYTES": "4096", "ORUX_EXECUTION_SLOTS": "2"}) as api:
        select = dict(row("select", "Select Context", "", [route("done", "Done", "ret")]),
                      value=dict(kind="object", properties=dict(context=ref("ports.entry.done"),
                                 indices=dict(kind="literal", value=[1]))))
        value = context("x" * 80000)
        value["messages"] += context("small")["messages"]
        for name, rows in [("keep", [ret("ret", "ports.entry.done")]),
                           ("reduce", [select, ret("ret", "ports.select.done")])]:
            version = publish(api, workflow(name, rows))["basis"]
            manager = dict(binding=f"workflow:{name}@{version}", outcome="done")
            design = graph(api, "model-" + name, "Custom Inference", contextWorkflow=manager)
            publish(api, design)
            runs = [api("run/submit", workflow=design["id"], input={"value": value},
                        idempotencyKey=name + str(i))["runId"] for i in range(2)]
            for rid in runs:
                result = finish(api, rid, "failed" if name == "keep" else "completed")
                assert api("usage/get", runId=rid)["calls"] == int(name == "reduce")
                if name == "reduce":
                    assert result["result"]["messages"][0] == context("small")["messages"][0]


if __name__ == "__main__":
    for test in (durable, provider, management, planning):
        with tempfile.TemporaryDirectory() as directory:
            test(Path(directory))
    provider_replacement("x" * 80000)
    print("Context capacity, restart and provider transport passed")
