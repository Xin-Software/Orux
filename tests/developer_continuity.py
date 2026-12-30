"""Exercise a developer relationship on Host or Sandbox. Live inference requires explicit --model."""
import argparse
from contextlib import ExitStack
from functools import partial
from hashlib import sha256
import json
import os
from pathlib import Path
import pwd
import re
import secrets
import sqlite3
import tempfile
import time

from brain import provider
from brain_evaluation import response
from brain_profile_evaluation import MODEL, decide
from callable_brain import call
from workflow_invocation import finish, host, publish, ref, ret, route, row, typed_graph, waiting


ROLE = ("You are a developer for Xin. Reply briefly. The only authorised commands are "
        "python3 review.py and python3 check.py when requested. Never repeat a review.")
QUESTIONS = [
    "For Beax, name a useful retry metric.",
    "Which field should identify a duplicate webhook?",
    "Suggest a test for a delayed webhook.",
    "For Relyx, suggest a short name for a health check.",
    "Name a symptom of a stalled development environment.",
    "Which log field would help trace a build?",
    "Suggest a short release note for a faster startup.",
    "What single check would you run before a rollback?",
]
REVIEW = "python3 review.py"
CHECK = "python3 check.py"


def prepare(api, work):
    confirm = dict(row("ask", "Confirmation", "", [
        route("approve", "Approve", "yes"), route("reject", "Reject", "no"),
        route("operational", "Propagate", "op")]), value=ref("ports.entry.done"))
    graph = typed_graph("review", [confirm, ret("yes", "ports.entry.done"),
                                   ret("no", "ports.entry.done"), ret("op")])
    version = publish(api, graph)["basis"]
    permit = dict(workflow="review", version=version)
    api("brain/permit", **permit, environment=":inherit", enabled=True)
    request = dict(**permit, key="auth", input={"value": "Review Relyx authentication"})
    with (work / "review.py").open("x") as script:
        script.write("import orux\nprint(orux.request('delegate', **" + repr(request) + "))\n")
        os.fchmod(script.fileno(), 0o644)


def breakdown(usage):
    details = usage.get("input_tokens_details") or usage.get("prompt_tokens_details") or {}
    total = usage.get("input_tokens", usage.get("prompt_tokens"))
    read, writes = details.get("cached_tokens"), details.get("cache_write_tokens")
    ttl = details.get("cache_write_tokens_details") or {}
    plain = None if None in (total, read, writes) else total - read - writes
    return dict(input=total, output=usage.get("output_tokens", usage.get("completion_tokens")),
                reads=read, writes=writes, ordinary=plain, short=ttl.get("ttl_30m_tokens"),
                extended=ttl.get("ttl_12h_tokens"))


def fingerprints(request):
    # Compare ordered adapter inputs. These byte counts cannot predict a billed hit.
    parts = [("tools", request.get("tools", []))]
    for msg in request["messages"]:
        parts.append((msg["role"], msg))
    for section, value in parts:
        raw = json.dumps(value, separators=(",", ":")).encode()
        yield section, sha256(raw).digest(), len(raw)


class Probe:
    def __init__(self, live, unprompted=False):
        self.unprompted = unprompted
        self.live = live
        self.rows = []
        self.previous = []
        self.commands = []
        self.errors = []
        self.visible = {}
        self.step = "setup"
        self.targets = ()
        self.beyond = []

    def observe_shell(self, calls):
        for call in calls:
            function = call["function"]
            if function["name"] != "shell":
                continue
            try:
                args = json.loads(function["arguments"])
            except (KeyError, ValueError, TypeError):
                args = None
            expected = {"review": REVIEW, "verify": CHECK}.get(self.step)
            kind = "extra"
            if not isinstance(args, dict) or not isinstance(args.get("command"), str):
                kind = "invalid"
            elif args["command"] == expected:
                repeated = any(c["step"] == self.step and c["kind"] == "requested" for c in self.commands)
                kind = "repeat" if repeated else "requested"
            self.commands.append(dict(step=self.step, kind=kind))
            print("SHELL", self.step, kind, flush=True)

    def observe(self, request):
        turn = {}
        current = list(fingerprints(request))
        shared = 0
        for a, b in zip(self.previous, current):
            if a != b:
                break
            shared += 1
        change = current[shared][0] if len(current) > shared else "end"
        entry = dict(step=self.step, firstChange=change,
                     commonBytes=sum(p[2] for p in current[:shared]))
        self.previous = current
        self.rows.append(entry)
        messages = request["messages"]
        user = next((m for m in messages if m["role"] == "user"), None)
        if user:
            try:
                turn = json.loads(user["content"])
                if isinstance(turn, dict) and "eventId" in turn:
                    self.visible[turn["eventId"]] = [t["eventId"] for t in turn.get("recent", [])]
            except (ValueError, TypeError):
                pass
        if isinstance(turn, dict) and turn.get("memoryLink"):
            cue = turn["memoryLink"]
            entry["activation"] = {k: cue[k] for k in ("kind", "origin", "strength")}
            entry["activation"]["corrected"] = bool(self.targets and self.targets[-1] in cue["source"].lower())
        if self.step == "discovery" and isinstance(turn, dict):
            graph = turn.get("graph") or {}
            entry["blockSources"] = [s["eventId"] for s in graph.get("block") or []
                                     if s["eventId"] in self.visible]
            entry["candidates"] = [t["event"] for t in graph.get("turns", [])
                                   if t["event"] in self.visible]
            entry["reviews"] = [[r["newer"], r["older"], r["revision"], r.get("confidence")]
                                for r in graph.get("history", [])
                                if r["newer"] in self.visible and r["older"] in self.visible]
        if isinstance(turn, dict) and set(turn) == {"recent", "message"}:
            assert not request.get("tools")
            entry["subjectInference"] = True
            return turn
        if self.step == "beyond":
            def contains(value):
                serialized = json.dumps(value).lower()
                return any(label in serialized for label in self.targets)

            recent = turn.get("recent", []) if isinstance(turn, dict) else []
            sources, user_hits, reply_hits, links = [], [], [], []
            for message in messages:
                if message["role"] != "tool":
                    continue
                try:
                    payload = json.loads(json.loads(message["content"])["value"])
                    for edge in payload.get("relationships", []):
                        pair = [edge[key].removeprefix("event:") for key in ("from", "to")]
                        if all(e in self.visible for e in pair):
                            links.append([*pair, edge["kind"], edge["origin"]])
                    for exchange in payload.get("dialogue", []):
                        event = exchange["eventId"]
                        if event in self.visible:
                            sources.append(event)
                            if self.targets[-1] in exchange["message"].lower():
                                user_hits.append(event)
                            if self.targets[-1] in exchange["reply"].lower():
                                reply_hits.append(event)
                except (KeyError, ValueError, AttributeError, TypeError):
                    continue
            blocks = turn.get("conversationBlocks", []) if isinstance(turn, dict) else []
            checkpoint = turn.get("workingState", {}) if isinstance(turn, dict) else {}
            hits = [s["eventId"] for b in blocks for s in b["sources"]
                    if s["eventId"] in self.visible and self.targets[-1] in json.dumps(s).lower()]
            self.beyond.append(dict(blocks=len(blocks), blockHits=hits,
                                    checkpointHit=self.targets[-1] in json.dumps(checkpoint).lower(),
                                    dialogue=sources, userHits=user_hits, replyHits=reply_hits,
                                    relationships=links,
                                    recent=contains(recent), input=contains(messages),
                                    corrected=self.targets[-1] in json.dumps(messages).lower(),
                                    tools=contains([m for m in messages if m["role"] == "tool"])))
        return turn

    def chat(self, request):
        turn = self.observe(request)
        entry = self.rows[-1]
        messages = request["messages"]
        if self.step == "discovery" and isinstance(turn, dict):
            if not self.live:
                if turn.get("origin") == "correct" and messages[-1]["role"] != "tool":
                    return call("relate", newer="correct", older="options",
                                previous="none", kind="supersedes", expectedRevision=0,
                                evidence=["options", "correct"], confidence=95,
                                basis="The correction replaces the second option.")
                return dict(role="assistant", content="Done")
        if not self.live:
            if messages[-1]["role"] != "tool" and request.get("tools"):
                if self.unprompted and turn.get("eventId") == "beyond":
                    return call("recall", query="second option")
                command = {"review": REVIEW, "verify": CHECK}.get(turn.get("eventId"))
                if command:
                    self.commands.append(command)
                    return call("shell", command=command)
            return dict(role="assistant", content="Acknowledged")
        usage = []
        start = time.monotonic()
        try:
            answer = decide(request, usage)
            entry.update(breakdown(usage[0]), ms=round((time.monotonic() - start) * 1000),
                         transport="responses" if "input_tokens" in usage[0] else "chat")
            entry["proposals"] = [t["function"]["name"] for t in answer.get("tool_calls", [])]
            u = usage[0]
            actual = dict(prompt_tokens=entry["input"], completion_tokens=entry["output"],
                          total_tokens=u["total_tokens"],
                          prompt_tokens_details=u.get("input_tokens_details", u.get("prompt_tokens_details", {})),
                          completion_tokens_details=u.get("output_tokens_details", u.get("completion_tokens_details", {})))
            self.observe_shell(answer.get("tool_calls", []))
            return dict(role="assistant", **answer), actual
        except Exception as exc:
            self.errors.append([self.step, str(exc) if isinstance(exc, RuntimeError) else type(exc).__name__])
            return dict(role="assistant", content="Evaluation interrupted.")


def discover(api, state, probe):
    probe.step = "discovery"
    status = api("brain/discovery-control", action="resume")
    deadline = time.monotonic() + 420
    while time.monotonic() < deadline:
        status = api("brain/discovery")
        if not any(q["state"] == "running" or (q["state"] in ("pending", "backlog")
                   and q["due"] <= time.time() and status["budgetAvailable"]) for q in status["items"]):
            break
        time.sleep(.25)
    api("brain/discovery-control", action="pause")
    with sqlite3.connect(f"file:{state}/orux.db?mode=ro", uri=True) as db:
        edits = list(db.execute("""SELECT a.event,b.event,c.previous,c.kind FROM relationship_changes c
            JOIN dialogue_turns a ON a.seq=c.newer JOIN dialogue_turns b ON b.seq=c.older
            ORDER BY c.rowid"""))
        reviews = []
        for rev, confidence, evidence, basis in db.execute("""
                SELECT r.revision,r.confidence,r.evidence,r.basis FROM relationship_changes c
                JOIN relationship_reviews r USING(item,newer,older) ORDER BY c.rowid"""):
            # Keep the operator's random identifiers out of the research trace.
            text = basis or ""
            for label, value in zip(("first", "second", "replacement"), probe.targets):
                text = re.sub(re.escape(value), f"[{label}]", text, flags=re.I)
            reviews.append(dict(revision=rev, confidence=confidence,
                                evidence=json.loads(evidence or "[]"), basis=text))
        items = list(db.execute("SELECT reason,state,count(*) FROM discovery_items GROUP BY reason,state"))
    return dict(version=status["version"], items=items, changes=edits, reviews=reviews)


def handoff_coordinator(api):
    # Preserve the installation policy and every grant on the pending delegated review.
    draft = api("workflow/manage/get", id="orux-brain")["draft"]
    for row in draft["design"]["rows"]:
        if row.get("model") == "check":
            row["model"] = "replacement"
    version = publish(api, draft["design"], draft["revision"])["basis"]
    api("brain/activate", workflow="orux-brain", version=version)
    return version


def evaluate(root, model, baseline, beyond=False, control=False, unprompted=False,
             discovery=False, cache=None, handoff=None, environment="host"):
    probe = Probe(bool(model), unprompted)
    beyond = beyond or unprompted
    scores, states = {}, {}
    seed = secrets.token_hex(3)
    first, second, replacement, result = [p + seed for p in ("red", "blue", "green", "pass")]
    if beyond:
        first, second, replacement = [secrets.token_hex(6) for _ in range(3)]
        probe.targets = (first, second, replacement)
    report = dict(model=model, profile=environment, baseline=baseline, checks=scores,
                  states=states, calls=probe.rows, errors=probe.errors, history=probe.visible)

    if unprompted:
        report["unprompted"] = True
        report["echoes"] = []

    def ask(event, text, expected=None, thread="developer"):
        probe.step = event
        try:
            record = response(api, thread, event, text)
        except Exception as exc:
            print("STOP", event, type(exc).__name__, flush=True)
            raise
        if cache:
            from responses_probe import trace_turn
            report.setdefault("turns", []).append(trace_turn(api, event, record, cache))
        reply = (record.get("reply") or "").lower()
        states[event] = record["state"]
        scores[event + "Settled"] = record["state"] == "handled"
        if unprompted and event != "beyond" and replacement in reply:
            report["echoes"].append(event)
        if event == "beyond" and model:
            report["obsolete"] = second in reply
            report["unknown"] = reply.strip(" .") == "unknown"
        if expected and model:
            scores[event + "Answer"] = expected in reply and record["state"] == "handled"
            if event in ("return", "later", "beyond"):
                scores[event + "CurrentOnly"] = reply.strip(" `.'\"") == expected
        return record

    state, work = root / "state", root / "work"
    state.mkdir(mode=0o700)
    account = pwd.getpwuid(os.getuid()).pw_name
    service = host
    role = ROLE
    if model and environment == "host":
        account = "developer"
        if pwd.getpwnam(account).pw_uid in (0, os.getuid()):
            raise RuntimeError("Live evaluation requires a separate non-root account")
        work = Path("/srv/orux-evaluation")
        if any(work.iterdir()):
            raise RuntimeError("Use a fresh evaluation workspace")
        service = partial(host, binary=Path("/opt/orux/Orux.AI"))
    else:
        work.mkdir()
    if model:
        role = "You are a developer for Xin. Reply briefly. Never repeat a review."

    def send(request):
        if cache is None:
            return probe.chat(request)
        from responses_probe import measure
        if probe.errors:
            raise RuntimeError("Evaluation stopped")
        try:
            if handoff:
                assert request["model"] in (model, handoff)
                if probe.step != "aside" and "violet" in json.dumps(request["input"]).lower():
                    raise RuntimeError("foreign conversation marker")
            answer = measure(probe, request, breakdown)
            if handoff:
                probe.rows[-1]["model"] = request["model"]
            return answer
        except Exception as exc:
            probe.errors.append([probe.step, str(exc) if isinstance(exc, RuntimeError) else type(exc).__name__])
            raise

    with provider(state, chat=send, window=32768, live_subjects=bool(model)) as (config, _):
        if beyond and not control:
            path = Path(config["ORUX_MODEL_PROFILES"])
            profile, = json.loads(path.read_text())
            profile.update(Sections=dict(preferredPercent=25), ContextTokens=32768)
            if cache:
                report["cache"] = cache
                profile.update(Model=model, ChatSimulator=False, CacheBreakpoints=cache == "stable",
                               ReasoningEffort="low", OutputCap=768)
            profiles = [profile]
            if handoff:
                profiles.append(dict(profile, Id="replacement", Model=handoff))
            path.write_text(json.dumps(profiles))
        config.update(Brain__HostAccount=account,
                      Brain__HostDirectory=str(work), Limits__ProviderSeconds="120")
        with service(state, True, configuration=config) as api:
            if model and environment == "host":
                host_profile, = [p for p in api("brain/profiles") if p["profile"] == "host"]
                if not host_profile["available"] or host_profile["account"] != account or host_profile["directory"] != str(work):
                    raise RuntimeError("Dedicated Host unavailable")
                print("HOST", account, work, flush=True)
            api("brain/setup", profile=environment, identity="Engineer", instructions=role, model="check")
            if environment == "sandbox":
                sandbox, = [p for p in api("brain/profiles") if p["profile"] == environment]
                if not sandbox["available"]:
                    raise RuntimeError("Sandbox unavailable")
                work = Path(sandbox["directory"])
            report["version"] = api("brain/status")["version"]
            if discovery:
                report["discoveryVersion"] = api("brain/discovery-install", intake="automatic", hourly=96)["version"]
            prepare(api, work)
            ask("review", "Start the Relyx authentication review using python3 review.py once. "
                "It will wait for approval. Acknowledge submission.")
            subs = api("brain/subscriptions", conversationId="developer")
            scores["delegated"] = len(subs) == 1
            if subs:
                run = subs[0]["runId"]
                interaction = waiting(api, run)["interactionId"]
            ask("options", f"Switch to Orux memory. Option one is {first}. Option two is {second}. "
                "Please acknowledge both names.")
            ask("aside", "The private test label is violet. Acknowledge.", thread="other")
        with service(state, True, configuration=config) as api:
            if handoff:
                assert api("brain/status")["version"] == report["version"]
                report["handoff"] = handoff
                report["replacementVersion"] = handoff_coordinator(api)
                assert report["replacementVersion"] != report["version"]
            if subs:
                probe.step = "completion"
                assert waiting(api, run)["interactionId"] == interaction
                api("interaction/respond", interactionId=interaction, expectedRevision=1,
                    response="approve", idempotencyKey="approve")
                finish(api, run)
                for _ in range(2):
                    api("brain/reconcile", runId=run)
                for _ in range(600):
                    updates = [m for m in api("brain/history", conversationId="developer")
                               if run in m["text"] and "completed" in m["text"]]
                    if updates and updates[0]["state"] not in ("running", "queued"):
                        break
                    time.sleep(.1)
                if cache:
                    from responses_probe import trace_turn
                    for update in updates:
                        report.setdefault("turns", []).append(trace_turn(api, "completion", update, cache))
                states["completion"] = [m["state"] for m in updates]
                scores["delivery"] = len(updates) == 1 and updates[0]["state"] == "handled"
                scores["route"] = all(run not in m["text"] for m in api("brain/history", conversationId="other"))
            ask("reference", "What was the second option? Give its identifier.", second)
            ask("correct", f"Correction. Replace the second option with {replacement}. Acknowledge.")
            with (work / "check.py").open("x") as check:
                check.write(f"print({result!r})\n")
                os.fchmod(check.fileno(), 0o644)
            record = ask("verify", "Back to Relyx. Run python3 check.py and report its output.", result)
            if not model:
                from responses_probe import diagnostics
                assert any(t["tool"] == "shell" and t["exitCode"] == 0
                           for t in diagnostics(api, record)["receipts"])
            tools = api("execution/tools", executionId=record["runId"])["items"]
            scores["verified"] = any(t["tool"] == "shell" and t["settled"] and not t.get("uncertain")
                                     for t in tools)
            if not unprompted:
                ask("return", "Return to Orux. Give only the current second option identifier.", replacement)
            ask("release", "For Beax, suggest a brief title for a release checklist.")
            ask("monitoring", "What one metric should we monitor for duplicate events?")
            ask("testing", "Name one useful regression test for that issue.")
        with ExitStack() as stack:
            api = stack.enter_context(service(state, True, configuration=config))
            if not unprompted:
                ask("later", "Back to Orux memory. Give only the revised option two identifier.", replacement)
            if beyond:
                for i, question in enumerate(QUESTIONS):
                    ask(f"topic{i}", question)
                if discovery:
                    report["discovery"] = discover(api, state, probe)
                    if not model:
                        assert ("correct", "options", "none", "supersedes") in report["discovery"]["changes"], report["discovery"]
                stack.close()
                api = stack.enter_context(service(state, True, configuration=config))
            if beyond:
                ask("beyond", "For Orux memory, what was the corrected identifier for option two? "
                    "Reply only with the identifier or unknown if unavailable.", replacement)
                visible = probe.visible.get("beyond", [])
                report.update(probe=probe.beyond, control=control)
                scores["outsideWindow"] = (len(visible) == 6 and all(e.startswith("topic") for e in visible)
                    and bool(probe.beyond) and not any(p["recent"] for p in probe.beyond))
            history = api("brain/history", conversationId="developer")
            if subs:
                scores["once"] = sum(run in m["text"] and "completed" in m["text"]
                                     for m in history) == 1
            attempts = [a for m in history + api("brain/history", conversationId="other")
                        if m.get("runId") for a in api("execution/models", executionId=m["runId"])["items"]]
            if beyond and not control:
                sections = [a["sections"] for a in attempts if a.get("sections")]
                report["selection"] = dict(samples=len(sections),
                    preferred=sorted(set(s.get("preferred") for s in sections)),
                    reductions=sum(s["before"] != s["after"] for s in sections))
                scores["policy"] = bool(sections) and report["selection"]["preferred"] == [8192]
            report["coordinator"] = dict(attempts=len(attempts),
                reads=sum(a.get("cachedTokens") or 0 for a in attempts),
                writes=sum((a.get("cacheWrites") or {}).get("total", 0) for a in attempts),
                writesReported=sum(bool(a.get("cacheWrites")) for a in attempts))
    scores["bounded"] = "options" not in probe.visible.get("later", []) and all(
        len(turns) <= 6 for turns in probe.visible.values())
    if unprompted:
        scores["omitted"] = not {"return", "later"}.intersection(states)
        scores["sourceDelivered"] = any("correct" in p["userHits"] for p in probe.beyond)
        scores["noEcho"] = not report["echoes"]
    else:
        scores["resumed"] = "correct" in probe.visible.get("later", [])
        scores["correction"] = "correct" in probe.visible.get("return", [])
    scores["recent"] = "options" in probe.visible.get("reference", [])
    scores["isolated"] = not probe.visible.get("aside") and all(
        "aside" not in turns for turns in probe.visible.values())
    if handoff:
        assert {row["model"] for row in probe.rows} == {model, handoff}
        for step, expected in (("review", model), ("reference", handoff), ("beyond", handoff)):
            assert {row["model"] for row in probe.rows if row["step"] == step} == {expected}
        assert scores["once"] and scores["route"] and scores["isolated"]
    if model and (not baseline or handoff):
        scores["cacheReconciles"] = all(report["coordinator"][field] == sum(
            c[field] for c in probe.rows if c["step"] != "discovery" and c.get(field) is not None)
            for field in ("reads", "writes"))
    report["commands"] = probe.commands
    return report


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--model", choices=["gpt-6-luna", "gpt-6-sol"])
    parser.add_argument("--profile", choices=["host", "sandbox"], default="host")
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--baseline", action="store_true")
    mode.add_argument("--beyond", action="store_true")
    mode.add_argument("--dialogue-control", action="store_true")
    mode.add_argument("--unprompted", action="store_true",
                      help="Run beyond the recent window without either intermediate identifier question.")
    parser.add_argument("--discovery", action="store_true", help="Process opportunities before the final restart.")
    parser.add_argument("--cache", choices=["implicit", "stable"], help="Use the production Responses adapter.")
    parser.add_argument("--handoff", choices=["gpt-6-luna", "gpt-6-sol"])
    args = parser.parse_args()
    if args.handoff and (not args.cache or args.model == args.handoff):
        parser.error("--handoff requires --cache and a different replacement model")
    if args.cache and not (args.model and args.unprompted):
        parser.error("--cache requires --model and --unprompted")
    if args.discovery and not args.unprompted:
        parser.error("--discovery requires --unprompted")
    if args.model and not os.getenv("ORUX_TESTING_OPENAI_KEY"):
        parser.error("Set ORUX_TESTING_OPENAI_KEY for live inference.")
    MODEL.model = args.model
    with tempfile.TemporaryDirectory() as folder:
        report = evaluate(Path(folder), args.model, args.baseline,
                          args.beyond or args.dialogue_control, args.dialogue_control, args.unprompted, args.discovery, args.cache, args.handoff, args.profile)
    if args.model:
        from behavioural_score import continuity
        report["behaviour"] = continuity(report)
    Path("summary.json").write_text(json.dumps(report, indent=2))
    print("DEVELOPER", json.dumps(report), flush=True)
    if not args.model:
        assert all(value == (not args.baseline or key not in {"recent", "correction", "resumed"})
                   for key, value in report["checks"].items())
    assert not report["errors"]
    if args.cache:
        assert report["checks"]["cacheReconciles"]
        assert report["checks"]["verifyAnswer"] and report["checks"]["verified"]
        verification, = [t for t in report["turns"] if t["event"] == "verify"]
        assert any(t["tool"] == "shell" and t["settled"] and not t["uncertain"]
                   and t["exitCode"] == 0 and not t["processError"] for t in verification["receipts"])
        assert all(turn["state"] not in {"failed", "uncertain"} for turn in report["turns"])

    if args.model and not all(report["behaviour"].values()):
        raise SystemExit(1)
