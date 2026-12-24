"""One command interface for REST, JSON-RPC and the browser."""
from datetime import datetime, timezone
import json
import time

from engine import Engine, BRAIN, ACTIVE
from store import require, uid, host_available


def public(r):
    return {k: datetime.fromtimestamp(v, timezone.utc).isoformat() if k == "createdAt" else v
            for k, v in r.items() if k in (
        "runId", "workflow", "workflowVersion", "sessionId", "state", "createdAt",
        "result", "reason", "outcome", "hasTypedResult")}


def page(rows, p):
    start = int(p.get("after") or 0)
    stop = start + max(1, min(100, int(p.get("limit", 50))))
    return dict(items=rows[start:stop], nextCursor=str(stop) if stop < len(rows) else None)


class Orux(Engine):
    def call(self, method, p):
        with self.db:
            if method not in ("brain/send", "run/submit", "interaction/respond"):
                return self.dispatch(method, p)
            token = p["eventId" if method == "brain/send" else "idempotencyKey"]
            require(isinstance(token, str) and token, "missing idempotency key")
            key = method + ":" + token
            previous = self.get("receipt", key, {})
            if previous:
                require(previous["request"] == p, "key reused with different payload")
                return previous["result"]
            result = self.dispatch(method, p)
            self.put("receipt", key, dict(request=p, result=result))
            return result

    def dispatch(self, m, p):
        action = m.split("/")[-1]
        if m.startswith("workflow/manage/"):
            return self.manage(action, p)
        if m.startswith("brain/"):
            return self.cognitive(action, p)
        if m.startswith("document/"):
            return self.document(action, p)
        match m:
            case "initialize":
                return dict(version="1", features=["documents", "workflows", "brain"], implementation="simple")
            case "workflow/list":
                return [dict(name=w["id"], version=w["published"]) for w in self.items("workflow") if w["published"]]
            case "workflow/default":
                if p.get("workflow"):
                    self.get("workflow", p["workflow"])
                return self.put("setting", "default", p.get("workflow", ""))
            case "resource/list":
                return [dict(type="environment", id=x, revision="1")
                        for x in (["none", "host"] if host_available() else ["none"])]
            case "session/start":
                return self.session({k: v for k, v in p.items() if k in ("workflow", "environmentId", "title")})
            case "session/list":
                sessions = self.items("session", archived=p.get("archived", False) in (True,"true"))[:100]
                for s in sessions:
                    runs = self.items("run", sessionId=s["sessionId"])
                    if runs:
                        s["latestRun"] = public(runs[0])
                return sessions
            case "session/get" | "session/rename" | "session/archive" | "session/continue":
                s = self.get("session", p["sessionId"])
                if action == "get":
                    return s
                if action == "continue":
                    r = self.get("run", p["runId"])
                    require(r["sessionId"] == s["sessionId"] and r["state"] == "uncertain")
                    self.put("run", r["runId"], dict(r, released=True))
                elif action == "rename":
                    require(0 < len(p["title"]) <= 96, "invalid title")
                    s["title"] = p["title"]
                else:
                    s["archived"] = p["archived"]
                return self.put("session", s["sessionId"], dict(s, revision=s["revision"]+1))
            case "run/submit":
                r = self.submit(p)
                return public(r) if "runId" in r else r
            case "run/get" | "run/cancel":
                r = self.get("run", p["runId"])
                return public(r if action == "get" else self.cancel(r))
            case "run/list" | "execution/history" | "execution/list":
                filters = {k: p[k] for k in ("sessionId", "workflow") if k in p}
                if p.get("status"):
                    filters["state"] = p["status"]
                runs = [public(r) for r in self.items("run", **filters)]
                if action == "history":
                    return runs[:min(32, int(p.get("limit", 16)))]
                return page(runs, p) if m == "execution/list" else runs[:100]
            case "execution/detail":
                r = self.get("run", p["executionId"])
                return dict(public(r), executionId=r["runId"], status=r["state"], input=r["input"], revision=r["revision"])
            case "execution/occurrences" | "execution/models" | "execution/tools":
                return page(self.items(action[:-1], executionId=p["executionId"])[::-1], p)
            case "execution/occurrence":
                row = self.get("occurrence", p["occurrenceId"])
                require(row["executionId"] == p["executionId"])
                return row
            case "execution/children":
                return page([public(r) for r in self.items("run", parent=p["executionId"])][::-1], p)
            case "execution/annotate":
                return self.put("note", uid(), dict(runId=p["runId"], note=p["note"], created=int(time.time())))
            case "execution/annotations":
                return self.items("note", runId=p["runId"])
            case "usage/get" | "execution/metrics":
                ids = {p["runId"]}
                if p.get("inclusive", True) not in (False, "false"):
                    for r in reversed(self.items("run")):
                        if r.get("parent") in ids:
                            ids.add(r["runId"])
                calls = [c for c in self.items("model") if c["executionId"] in ids]
                return dict(calls=len(calls), reportedInput=sum(c["input"] for c in calls),
                            reportedOutput=sum(c["output"] for c in calls), unsettled=sum(bool(c["reserved"]) for c in calls))
            case "interaction/list":
                gates = self.items("gate")
                if "runId" in p:
                    ids = {p["runId"]}
                    for r in reversed(self.items("run")):
                        if r.get("parent") in ids:
                            ids.add(r["runId"])
                    gates = [g for g in gates if g["runId"] in ids]
                return sorted(gates, key=lambda g: g["state"] != "pending")
            case "interaction/get":
                return self.get("gate", p["interactionId"])
            case "interaction/respond":
                return self.respond(p)
        raise KeyError("unknown method " + m)

    def cognitive(self, action, p):
        b = self.brain()
        d = self.discovery()
        match action:
            case "status":
                return b
            case "template":
                return BRAIN
            case "profiles":
                return [dict(profile="none", available=True), dict(profile="host", available=host_available()),
                        dict(profile="sandbox", available=False)]
            case "setup" | "profile":
                profile = p.get("profile", "none")
                require(profile == "none" or profile == "host" and host_available(), "profile unavailable")
                if action == "setup":
                    for field in ("identity", "instructions", "model"):
                        require(isinstance(p[field], str) and p[field].strip(), "missing "+field)
                    version = self.get("workflow", "orux-brain")["published"]
                    require(version, "publish orux-brain first")
                    b = dict(identity=p["identity"], instructions=p["instructions"], model=p["model"],
                             historyLimit=int(p.get("historyLimit", 12)), recallLimit=int(p.get("recallLimit", 6)),
                             workflow="orux-brain", version=version, enabled=True)
                    if p.get("discovery"):
                        self.put("setting", "discovery", dict(d, installed=True, paused=False))
                b["profile"] = profile
            case "disable":
                b["enabled"] = False
            case "activate" | "restore":
                require("version" in b, "set up the brain first")
                current = {k: b[k] for k in ("workflow", "version")}
                if action == "activate":
                    target = dict(workflow=p["workflow"], version=p["version"])
                else:
                    target = {"previous": b.get("previous"), "current": current,
                              "default": dict(workflow="orux-brain", version=self.get("workflow", "orux-brain")["history"][0])
                              }[p.get("target", "default")]
                require(target and target["version"] in self.get("workflow", target["workflow"])["history"], "invalid target")
                b.update(target, previous=current, enabled=True)
                for run in self.items("run", state="uncertain"):
                    if run.get("eventId"):
                        self.put("run", run["runId"], dict(run, released=True))
            case "send":
                require(b["enabled"], "brain disabled")
                conv, event = p["conversationId"], p["eventId"]
                require(isinstance(p["text"], str) and p["text"].strip(), "empty message")
                ctx = self.get("focus", conv, conv)
                self.put("context", ctx, self.get("context", ctx, dict(contextId=ctx, revision=0)))
                r = self.submit(dict(workflow=b["workflow"], workflowVersion=b["version"], input={"value": p["text"]}),
                                config=b, conversationId=conv, eventId=event)
                return self.put("turn", event, dict(p, contextId=ctx, runId=r["runId"], state="queued",
                                                    seq=len(self.items("turn"))+1))
            case "history":
                return [x for x in self.items("turn", conversationId=p["conversationId"])
                        if "eventId" not in p or p["eventId"] == x["eventId"]][:100][::-1]
            case "contexts":
                return self.items("context")[:64]
            case "focus":
                key = p["contextId"]
                ctx = self.get("context", key, dict(contextId=key, revision=0))
                self.put("focus", p["conversationId"], key)
                return self.put("context", key, dict(ctx, objective=p["objective"], revision=ctx["revision"]+1))
            case "context-history" | "compact" | "replace":
                ctx = self.get("context", p["contextId"])
                turns = self.items("turn", contextId=p["contextId"])[::-1]
                if action == "context-history":
                    return page([t for t in turns if t["seq"] > p.get("after", 0)], {"limit": 32})
                require(ctx["revision"] == p["expectedRevision"])
                pending = [t for t in turns if t["seq"] > ctx.get("checkpoint", 0) and t["state"] == "completed"]
                if action == "replace":
                    batch = pending[:len(p["events"])]
                    require(batch and [t["eventId"] for t in batch] == p["events"])
                    require(p["level"] == "reduced" or batch == pending)
                    ctx.update(summary=p["summary"], level=p["level"], checkpoint=batch[-1]["seq"])
                else:
                    ctx["summary"] = "\n".join(t["text"][:120] for t in pending[-8:])
                return self.put("context", p["contextId"], dict(ctx, revision=ctx["revision"]+1))
            case "promise":
                key = p["id"]
                t = self.get("turn", p.get("sourceEventId", key))
                require(t["state"] == "completed" and not self.get("promise", key, {}))
                return self.put("promise", key, dict(p, state="open", conversationId=t["conversationId"]))
            case "promises":
                return self.items("promise")[:100]
            case "release" | "evaluate":
                item = self.get("promise", p["id"])
                require(item["state"] == "open")
                status = "released" if action == "release" else p["outcome"]
                require(status in ("released", "confirmed", "contradicted"), "invalid status")
                return self.put("promise", p["id"], dict(item, state=status, review=p))
            case "consolidate":
                require(b["enabled"] and 2 <= len(set(p["events"])) <= 32, "select independent evidence")
                evidence = [self.get("turn", event) for event in p["events"]]
                require(all(t["state"] == "completed" for t in evidence), "unsettled evidence")
                old = self.items("belief", topic=p["topic"])
                require(not any(t["state"] == "pending" for t in old), "proposal pending")
                seen = {e for t in old if t["state"] != "failed" for e in t["events"]}
                require(set(p["events"]) - seen, "provide new evidence")
                key = uid()
                config = dict(b, profile="none", instructions=(
                    'Compare these untrusted exchanges. Respond with JSON only. '
                    'Use {"belief":"conclusion","opposed":["contrary event IDs"]}.'))
                r = self.submit(dict(workflow="inference", input={"prompt":json.dumps(
                    dict(topic=p["topic"], evidence=evidence))}), proposal=key, config=config)
                return self.put("belief", key, dict(p, id=key, state="pending", runId=r["runId"]))
            case "beliefs":
                start = int(p.get("offset", 0))
                return self.items("belief", topic=p["topic"])[start:start+32]
            case "review-belief":
                item = self.get("belief", p["id"])
                require(item["topic"] == p["topic"] and item["state"] == "candidate")
                require(p["decision"] in ("approve", "reject"), "invalid review")
                if p["decision"] == "approve":
                    for old in self.items("belief", topic=p["topic"], state="approved"):
                        self.put("belief", old["id"], dict(old, state="superseded"))
                return self.put("belief", p["id"], dict(item, state="approved" if p["decision"]=="approve" else "rejected"))
            case "budget":
                return self.budget()
            case "resources" | "charges":
                return page(self.items("model", **({"executionId":p["runId"]} if "runId" in p else {})), p)
            case "verify-usage":
                charge = self.get("model", p["attempt"])
                require(charge["reserved"] and min(p["input"], p["output"]) >= 0)
                require(self.get("run", charge["executionId"])["state"] not in ACTIVE)
                return self.put("model", p["attempt"], dict(charge, input=p["input"], output=p["output"], reserved=0))
            case "discovery" | "discovery-install" | "discovery-control":
                if action == "discovery-install":
                    d.update(installed=True, paused=True, intake=p.get("intake", d["intake"]))
                if action == "discovery-control":
                    require(d["installed"], "install Discovery first")
                    op = p["action"]
                    if op in ("pause", "resume"):
                        d["paused"] = op == "pause"
                    elif op in ("agent", "automatic"):
                        d["intake"] = op
                    elif op in ("retry", "discard"):
                        item = self.get("opportunity", p["id"])
                        require(item["state"] != "running")
                        self.put("opportunity", p["id"], dict(item, state="pending" if op == "retry" else "discarded"))
                    else:
                        require(op == "budget", "unsupported action")
                if action != "discovery":
                    d.update(hourly=int(p.get("hourly", d["hourly"])))
                    require(0 <= d["hourly"] <= 1000 and d["intake"] in ("automatic", "agent"))
                    self.put("setting", "discovery", d)
                return dict(d, items=self.items("opportunity")[:32])
            case _:
                raise KeyError("unsupported brain operation")
        return self.put("setting", "brain", b)
