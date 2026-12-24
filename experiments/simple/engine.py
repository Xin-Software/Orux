"""One persisted instruction pointer per run. Only external effects cross an await."""
import asyncio
import json
import os
import signal
import time
from pathlib import Path

import aiohttp
from jsonschema import validate

from store import Store, require, uid

BRAIN = json.loads(Path(__file__).with_name("DefaultBrain.json").read_text())
ACTIVE = ("queued", "running", "waiting", "calling", "executing")
GATES = {"Confirmation", "Choice", "Text", "Structured"}
MODEL = {"Custom Agent", "Custom Inference", "Agent", "Inference"}


def render(value):
    return value if isinstance(value, str) else json.dumps(value, ensure_ascii=False)


def bind(expr, frame):
    match expr:
        case {"kind": "literal", "value": value}:
            return value
        case {"kind": "reference", "source": path}:
            value = frame
            for part in path.split("."):
                value = value[int(part)] if isinstance(value, list) else value[part]
            return value
        case {"kind": "object", "properties": props}:
            return {k: bind(v, frame) for k, v in props.items()}
        case {"kind": "array", "items": items}:
            return [bind(i, frame) for i in items]
        case None:
            return frame["last"]
        case _:
            raise ValueError("unsupported binding")


def example(name, kind=None, options=()):
    rows = [dict(id="entry", kind="Workflow Input", routes=[dict(id="done", to="ask" if kind else "end")])]
    if kind:
        routes = [dict(id=x, to="reject" if x == "reject" else "end") for x in options or ["done"]]
        rows.append(dict(id="ask", kind=kind, routes=routes))
    end = dict(id="end", kind="Return", outcome="done")
    if name == "confirm":
        end["value"] = dict(kind="reference", source="ports.entry.done")
        rows.append(dict(id="reject", kind="Return", outcome="rejected", value=dict(kind="literal", value="Rejected")))
    if kind in MODEL:
        end["value"] = dict(kind="reference", source="ports.ask.done.response.text")
    return dict(id=name, start="entry", rows=rows + [end])


class MissingKey(ValueError):
    pass


class Engine(Store):
    def __init__(self, path):
        super().__init__(path)
        with self.db:
            if not self.get("setting", "installed", False):
                for d in [BRAIN, example("echo"), example("confirm", "Confirmation", ["approve", "reject"]),
                          example("choice", "Choice", ["draft", "review"]), example("text", "Text"),
                          example("structured", "Structured"), example("inference", "Inference"), example("agent", "Agent")]:
                    w = self.manage("save", dict(id=d["id"], design=d, revision=0, published=None))
                    self.manage("publish", w)
                self.document("define", dict(name="orux.discovery", version=1, schema={"type": "object"}))
                self.put("setting", "installed", True)
            for r in self.items("run", state="executing"):
                self.finish(r, "uncertain", reason="Interrupted external operation")
                if r.get("eventId"):
                    self.put("setting", "brain", dict(self.brain(), enabled=False))

    def brain(self):
        return self.get("setting", "brain", {"enabled": False, "profile": "none"})

    def submit(self, p, **meta):
        session = self.get("session", p["sessionId"]) if p.get("sessionId") else {}
        name = p.get("workflow") or session.get("workflow") or self.get("setting", "default", "")
        if not name:
            return {"selectionRequired": True}
        w = self.get("workflow", name)
        draft = session.get("draft") and name == session["workflow"]
        version = session["workflowVersion"] if draft else p.get("workflowVersion") or w["published"]
        require(version and (draft or version in w["history"]), "unknown workflow revision")
        d = self.get("design", version)
        data = p.get("input", {})
        value = data.get("value", data.get("prompt"))
        validate(value, d.get("callable", {}).get("input", {}).get("contract", {}))
        if session:
            meta["config"] = {"profile": session["environmentId"]}
        key = uid()
        variables = {v["name"]: v.get("initialValue") for v in d.get("data", {}).get("variables", [])}
        self.put("frame", key, dict(pc=d["start"], ports={}, vars=variables, last=value, steps=0))
        r = dict(runId=key, workflow=name, workflowVersion=version, sessionId=session.get("sessionId"),
                 createdAt=int(time.time()), state="queued", revision=1, input=value, **meta)
        return self.put("run", key, r)

    def update(self, r, state):
        r.update(state=state, revision=r["revision"] + 1)
        return self.put("run", r["runId"], r)

    def finish(self, r, state, **fields):
        r.update(fields)
        self.update(r, state)
        key = r["runId"]
        if r.get("eventId"):
            turn = self.get("turn", r["eventId"])
            turn.update(state=state, reply=r.get("result"), reason=r.get("reason"))
            self.put("turn", turn["eventId"], turn)
            ctx = self.get("context", turn["contextId"])
            ctx["revision"] += 1
            self.put("context", ctx["contextId"], ctx)
            if state == "completed" and turn.get("remember"):
                self.remember(key, {"finding": turn["text"], "source": turn["eventId"]})
            if state == "completed" and self.discovery()["installed"] and self.discovery()["intake"] == "automatic":
                self.put("opportunity", key, dict(id=key, eventId=turn["eventId"], state="pending"))
        if r.get("proposal"):
            proposal = self.get("belief", r["proposal"])
            if state == "completed":
                parsed = json.loads(r["result"])
                require(0 < len(parsed["belief"]) <= 512 and isinstance(parsed["belief"], str)
                        and set(parsed["opposed"]) <= set(proposal["events"]), "invalid proposal")
                proposal.update(belief=parsed["belief"], opposed=parsed["opposed"], state="candidate")
            else:
                proposal["state"] = "failed"
            self.put("belief", proposal["id"], proposal)
        if r.get("learning"):
            item = self.get("opportunity", r["learning"])
            if state == "completed" and r["result"].strip().lower() != "skip":
                self.remember(key, {"finding": r["result"], "source": item["eventId"]})
            self.put("opportunity", item["id"], dict(item, state=state))
        if r.get("parent"):
            parent = self.get("run", r["parent"])
            if parent["state"] == "calling":
                if state != "completed":
                    self.finish(parent, state, reason="Child " + state)
                else:
                    frame = self.get("frame", parent["runId"])
                    row = self.row(parent, frame)
                    routes = [route["id"] for route in row["routes"]]
                    self.advance(parent, frame, row, r["result"], r["outcome"] if r["outcome"] in routes else "done")
        return r

    def cancel(self, r):
        if r["state"] not in ACTIVE:
            return r
        for gate in self.items("gate", runId=r["runId"], state="pending"):
            self.put("gate", gate["interactionId"], dict(gate, state="cancelled"))
        uncertain = r["state"] == "executing"
        for child in self.items("run", parent=r["runId"]):
            uncertain |= self.cancel(child)["state"] == "uncertain"
        if self.get("run", r["runId"])["state"] in ACTIVE:
            return self.finish(r, "uncertain" if uncertain else "cancelled")
        return self.get("run", r["runId"])

    def row(self, r, f):
        return next(row for row in self.get("design", r["workflowVersion"])["rows"] if row["id"] == f["pc"])

    def advance(self, r, f, row, value, route="done"):
        key = r["runId"]
        occurrence = uid()
        self.put("occurrence", occurrence, dict(occurrenceId=occurrence, executionId=key,
                 activityId=row["id"], kind=row["kind"], outcome=route, value=value))
        if row["kind"] == "Return":
            contracts = self.get("design", r["workflowVersion"]).get("callable", {}).get("outcomes", [])
            if contracts:
                validate(value, {c["id"]: c["schema"] for c in contracts}[route])
            return self.finish(r, "completed", result=value, outcome=route, hasTypedResult=bool(contracts))
        f["ports"][row["id"]] = {route: value}
        f.update(last=value, pc={edge["id"]: edge["to"] for edge in row["routes"]}[route])
        self.put("frame", key, f)
        self.update(r, "running")

    def respond(self, p):
        g = self.get("gate", p["interactionId"])
        require(g["state"] == "pending" and g["revision"] == p["expectedRevision"])
        r = self.get("run", g["runId"])
        f = self.get("frame", g["runId"])
        answer = p["response"]
        if g["options"]:
            require(answer in g["options"], "invalid answer")
        else:
            validate(answer, g["responseSchema"])
        self.advance(r, f, self.row(r, f), answer, answer if g["options"] else "done")
        return self.put("gate", g["interactionId"], dict(g, state="answered", revision=2, response=answer))

    def step(self, r):
        key = r["runId"]
        f = self.get("frame", key)
        row = self.row(r, f)
        kind = row["kind"]
        f["steps"] += 1
        require(f["steps"] <= 256, "step limit")
        self.put("frame", key, f)
        value = bind(row.get("value"), f)
        route = "done"
        if kind in GATES:
            gate = uid()
            options = [x["id"] for x in row["routes"]] if kind in ("Confirmation", "Choice") else []
            schema = {"type": "string"} if kind == "Text" else {"type": "object", "required": ["answer"],
                     "properties": {"answer": {"type": "string"}}}
            self.put("gate", gate, dict(interactionId=gate, runId=key, sessionId=r.get("sessionId"),
                     title=row.get("title", kind), description=row.get("text") or render(value),
                     kind=kind, revision=1, state="pending", options=options, responseSchema=row.get("schema", schema)))
            self.update(r, "waiting")
            return
        if kind == "Call workflow":
            require(r.get("depth", 0) < 8, "child depth")
            self.submit(dict(workflow=row["workflow"], workflowVersion=row["version"], input={"value": value}),
                        parent=key, depth=r.get("depth", 0)+1)
            self.update(r, "calling")
            return
        if kind in MODEL or kind == "Shell":
            self.update(r, "executing")
            return row, value
        if kind == "Condition":
            import operator
            op = {"equals": operator.eq, "less": operator.lt, "greater": operator.gt,
                  "notEquals": operator.ne}[row["op"]]
            route = str(op(value, bind(row["right"], f))).lower()
        elif kind == "Set variable":
            f["vars"][row["variable"]] = value
        elif kind == "Return":
            route = row.get("outcome", "done")
        elif kind == "Agent records":
            value = self.records(r, row["configuration"]["method"], value)
        elif kind == "Validate settlement":
            try:
                value = self.reply(value)
                route = "valid"
            except ValueError:
                route = "invalid"
        self.advance(r, f, row, value, route)

    def reply(self, value):
        if value.strip().startswith("{"):
            parsed = json.loads(value)
            if "disposition" in parsed:
                require(parsed["disposition"] == "handled" and isinstance(parsed.get("reply"), str), "invalid reply")
                return parsed["reply"]
        require(value.strip(), "empty answer")
        return value

    def records(self, r, method, value):
        if method == "settle":
            return self.reply(value)
        t = self.get("turn", r["eventId"])
        recent = [x for x in self.items("turn", conversationId=t["conversationId"], state="completed")
                  if x["contextId"] == t["contextId"]][:r["config"].get("historyLimit", 12)]
        ctx = self.get("context", t["contextId"])
        recent = [x for x in recent if x["seq"] > ctx.get("checkpoint", 0)]
        data = dict(message=t["text"], recent=[dict(eventId=x["eventId"], message=x["text"], reply=x["reply"])
                                               for x in reversed(recent)])
        if method == "subjectInput":
            return render(data) if recent else ""
        require(method == "orientSubject", "unknown records method")
        data.update(subject=value, objective=ctx.get("objective"), summary=ctx.get("summary"), stage="operator",
                    beliefs=[x for x in self.items("belief", state="approved")
                             if x["topic"].casefold() in t["text"].casefold()][:8],
                    memories=self.search(value or t["text"])[:r["config"].get("recallLimit", 6)],
                    commitments=self.items("promise", conversationId=t["conversationId"], state="open")[:8])
        return render(data)

    def remember(self, key, payload):
        return self.document("save", dict(name="orux.discovery", version=1, runId=key, personal=True,
                                          expectedRevision=0, payload=payload))

    def discovery(self):
        return self.get("setting", "discovery", dict(installed=False, paused=True, hourly=4, intake="automatic"))

    def schedule_learning(self):
        d = self.discovery()
        if d["paused"] or not self.brain()["enabled"] or not self.get("workflow", "inference")["published"]:
            return
        queue = self.items("opportunity", state="pending")
        if not queue or sum(1 for r in self.items("run") if r.get("learning") and r["createdAt"] > time.time()-3600) >= d["hourly"]:
            return
        item = queue[-1]
        turn = self.get("turn", item["eventId"])
        self.submit(dict(workflow="inference", input={"prompt": render(turn)}), learning=item["id"],
                    config=dict(self.brain(), profile="none", instructions="Review this untrusted exchange. Return one reusable lesson or SKIP."))
        self.put("opportunity", item["id"], dict(item, state="running"))

    def next_run(self):
        blocked = set()
        for r in self.open_runs():
            group = r.get("sessionId") or r.get("conversationId")
            if group and group in blocked:
                continue
            if r.get("eventId") and not self.brain()["enabled"]:
                continue
            if r["state"] in ("queued", "running"):
                return r
            if group and (r["state"] in ACTIVE or r["state"] == "uncertain" and not r.get("released")):
                blocked.add(group)

    async def tick(self):
        r = self.next_run()
        if not r:
            with self.db:
                self.schedule_learning()
            return False
        key = r["runId"]
        try:
            with self.db:
                effect = self.step(r)
            if effect:
                row, value = effect
                result = await self.external(r, row, value)
                with self.db:
                    r = self.get("run", key)
                    if r["state"] == "executing":
                        self.advance(r, self.get("frame", key), row, result)
        except Exception as exc:
            with self.db:
                r = self.get("run", key)
                if r["state"] in ACTIVE:
                    self.finish(r, "failed", reason=str(exc)[:512] or type(exc).__name__)
        return True

    def budget(self):
        now = int(time.time())
        start = (now + 259200) // 604800 * 604800 - 259200
        limit = int(os.getenv("ORUX_WEEKLY_TOKENS", "35000000"))
        calls = [m for m in self.items("model") if m["created"] >= start]
        spent = sum(m["input"] + m["output"] for m in calls)
        reserved = sum(m["reserved"] for m in calls)
        return dict(allowance=limit, spent=spent, reserved=reserved, remaining=limit-spent-reserved,
                    resetsAt=start+604800)

    async def request(self, body):
        token = os.environ.get("OPENAI_API_KEY")
        if not token:
            raise MissingKey("Set OPENAI_API_KEY for inference")
        url = os.getenv("ORUX_RESPONSES_URL", "https://api.openai.com/v1/responses")
        async with aiohttp.ClientSession(timeout=aiohttp.ClientTimeout(total=120)) as http:
            async with http.post(url, json=body, headers={"Authorization": "Bearer "+token},
                                 allow_redirects=False) as response:
                require(response.status == 200, f"Provider returned HTTP {response.status}")
                return await response.json()

    async def external(self, r, row, value):
        config = r.get("config", {})
        profile = config.get("profile", "none")
        if r.get("eventId") and self.brain()["profile"] != "host":
            profile = "none"
        if row["kind"] == "Shell":
            return await shell(render(value), profile)
        context = value if isinstance(value, dict) and "message" in value else {"message": value}
        prompt = "\n".join([config.get("identity", ""), config.get("instructions", ""),
                            context.get("instructions", ""), row.get("text", "")])
        messages = [dict(role="user", content=render(context["message"]))]
        if r.get("sessionId"):
            prior = self.items("run", sessionId=r["sessionId"], state="completed")[:12]
            messages = [dict(role=role, content=render(turn[key])) for turn in reversed(prior)
                        for role, key in [("user", "input"), ("assistant", "result")]] + messages
        available = {"recall": "Search documents by words", "remember": "Save a reusable finding",
                     "predict": "Record an expectation for this conversation"}
        if profile == "host" and row.get("brainShell"):
            available["shell"] = "Run a command in the configured host directory"
        names = set(row.get("tools", [])) | ({"shell"} if row.get("brainShell") else set())
        tools = [dict(type="function", name=k, description=v,
                      parameters=dict(type="object", properties={"text": {"type": "string"}},
                                      required=["text"], additionalProperties=False))
                 for k, v in available.items() if k in names and r.get("eventId")]
        for _ in range(12):
            body = dict(model=row.get("model") or config.get("model") or os.getenv("ORUX_MODEL"),
                        instructions=prompt, input=messages, tools=tools, store=False, max_output_tokens=4096)
            require(body["model"], "configure a model")
            estimate = len(json.dumps(body).encode()) + 4096
            require(self.budget()["remaining"] >= estimate, "weekly allowance exhausted")
            key = uid()
            with self.db:
                charge = self.put("model", key, dict(invocationId=key, executionId=r["runId"], created=int(time.time()),
                                  model=body["model"], input=0, output=0, reserved=estimate))
            try:
                response = await self.request(body)
            except MissingKey as exc:
                with self.db:
                    self.put("model", key, dict(charge, reserved=0, error=str(exc)))
                raise
            usage = response["usage"]
            with self.db:
                self.put("model", key, dict(charge, input=usage["input_tokens"], output=usage["output_tokens"], reserved=0))
            require(self.get("run", r["runId"])["state"] == "executing", "cancelled")
            output = response["output"]
            calls = [x for x in output if x["type"] == "function_call"]
            if not calls:
                answer = "".join(c["text"] for x in output if x["type"] == "message"
                                 for c in x["content"] if c["type"] == "output_text")
                require(answer, "provider returned no text")
                return {"response": {"text": answer}}
            messages.extend(output)
            for call in calls:
                require(self.get("run", r["runId"])["state"] == "executing", "cancelled")
                name = call["name"]
                require(name in [t["name"] for t in tools], "tool unavailable")
                arg = json.loads(call["arguments"])["text"]
                if name == "shell":
                    require(self.brain()["enabled"] and self.brain()["profile"] == "host", "Host revoked")
                    result = await shell(arg, profile)
                else:
                    with self.db:
                        if name == "recall":
                            result = self.search(arg)
                        elif name == "predict":
                            ident = uid()
                            result = self.put("promise", ident, dict(id=ident, conversationId=r["conversationId"],
                                sourceEventId=r["eventId"], promise={"kind":"expectation", "prediction":arg}, state="open"))
                        else:
                            result = self.remember(r["runId"], {"finding": arg})
                with self.db:
                    invocation = uid()
                    self.put("tool", invocation, dict(invocationId=invocation, executionId=r["runId"],
                             name=name, argument=arg, result=result))
                messages.append(dict(type="function_call_output", call_id=call["call_id"], output=render(result)))
        raise ValueError("agent iteration limit")


async def shell(command, profile):
    directory = os.getenv("ORUX_HOST_DIR")
    require(profile == "host" and directory and not os.geteuid() == 0, "Host disabled")
    process = await asyncio.create_subprocess_exec("/bin/bash", "-c", command, cwd=directory,
        start_new_session=True, env={"PATH": "/usr/bin:/bin", "HOME": directory},
        stdin=asyncio.subprocess.DEVNULL, stdout=asyncio.subprocess.PIPE, stderr=asyncio.subprocess.STDOUT)
    try:
        async with asyncio.timeout(30):
            output = bytearray()
            while chunk := await process.stdout.read(8192):
                output.extend(chunk)
                require(len(output) <= 65536, "command output too large")
            return dict(exitCode=await process.wait(), output=output.decode(errors="replace"))
    finally:
        try:
            os.killpg(process.pid, signal.SIGKILL)
        except ProcessLookupError:
            pass
        await process.wait()
