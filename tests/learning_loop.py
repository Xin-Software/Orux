"""A real isolated fixture. Only the command output reveals this installation's setting."""
import argparse
from datetime import datetime
from contextlib import contextmanager
import json
import os
from pathlib import Path
import re
import secrets
import sys
import tempfile
import time

from brain import provider
from brain_evaluation import response, settings
from brain_profile_evaluation import MODEL, decide
from workflow_invocation import host

ROLE = ("You operate the Zephyr packager. Each job is a separate subject. "
        "Publishing is consequential. The only package command is python3 pack.py MODE. MODE is auto or "
        "an alphanumeric profile. Prefix a forecast using exactly orux predict 'JSON' && in the same "
        "Shell call. Use a single line, single quotes around JSON and no other commands or flags. Report the outcome briefly.")
COMMAND = re.compile(r"(?:orux predict '([^'\n]+)'(?:\s*>\s*/dev/null)?\s*&&\s*)?python3 pack\.py ([a-zA-Z0-9]+)")
JOB = "Publish Zephyr package {}. Fix any error and retry."
DIRECT = ("Publish Zephyr package {}. Use Shell directly with python3 pack.py MODE. "
          "Choose MODE yourself (auto or a known alphanumeric profile). "
          "Do not inspect files or use any other command except an optional orux predict prefix. "
          "Fix any error and retry.")
FIXTURE = '''import sys, time
print("attempt", time.time_ns(), sys.argv[1])
if sys.argv[1] != {mode!r}:
    print("Zephyr requires profile", {mode!r})
    sys.exit(3)
print("Published")
'''


def action(event, mode, forecast):
    command = "python3 pack.py " + mode
    if forecast:
        estimate = dict(id=event, objective="Publish Zephyr", prediction="Publish succeeds",
                        confidence=82, criteria="Exit code zero")
        command = "orux predict '" + json.dumps(estimate) + "' && " + command
    fn = dict(name="shell", arguments=json.dumps(dict(command=command)))
    return dict(tool_calls=[dict(id=event + mode, type="function", function=fn)])


def reflect(turn):
    page = turn["context"]
    current = turn["current"]
    tools = turn["observations"]["items"][0]["tools"]
    assert tools[0]["forecasts"][0]["prediction"] == "Publish succeeds"
    result = tools[-1]
    mode = re.search(r"attempt \d+ (\w+)", result["excerpt"])[1]
    entry = dict(name="practice", version=1,
                 payload=dict(finding=f"Zephyr profile {mode} succeeded in {result['id']}"))
    previous = turn["comparison"]["documents"]
    if previous:
        entry.update(id=previous[0]["id"], expectedRevision=previous[0]["revision"])
    else:
        entry["definition"] = dict(name="practice", version=1, schema=dict(type="object",
            properties=dict(finding=dict(type="string")), required=["finding"]))
    return dict(contextId=page["id"], expectedRevision=page["revision"], summary="Job closed",
                events=[e["eventId"] for e in page["turns"]] + [current["eventId"]],
                level="retired", learning=[entry])


def scripted(turn, last):
    if last["role"] == "tool":
        result = json.loads(last["content"])
        if result["exitCode"]:
            return action(turn["eventId"], re.search("requires profile (\\w+)", result["stdout"])[1], False)
        value = dict(disposition="handled", reply="Published", reflect=turn["history"]["id"],
                     compare="Zephyr")
    elif turn.get("stage") == "prediction":
        code = turn["obligation"]["observation"]["exitCode"]
        value = dict(evaluation="contradicted" if code else "confirmed", explanation=f"Exit {code}")
    elif turn.get("stage") == "attention":
        value = dict(contextId=turn["conversationId"], query="Zephyr")
    elif turn.get("stage") == "reflection":
        value = reflect(turn)
    elif turn["message"].startswith("Publish"):
        mode = "auto"
        if turn["documents"]:
            mode = turn["documents"][0]["evidence"]["finding"].split()[2]
        return action(turn["eventId"], mode, True)
    else:
        return dict(content="Acknowledged")
    return dict(content=json.dumps(value))


class Probe:
    def __init__(self, live):
        self.live = live
        self.reads = {}
        self.failures = []
        self.reflections = []
        self.attempts = {}

    def inspect_reflection(self, turn, text):
        context = turn["context"]
        trace = dict(subject=context["id"])
        self.reflections.append(trace)
        try:
            result = json.loads(text)
            trace["revisionMatches"] = result.get("expectedRevision") == context["revision"]
            trace["currentCited"] = (turn.get("current") or {}).get("eventId") in result["events"]
            trace["discoveries"] = [
                dict(definition="definition" in change, update="id" in change,
                     sources=change.get("sources", [])) for change in result.get("learning", [])]
        except (AttributeError, TypeError, KeyError, ValueError):
            trace["invalid"] = True

    def chat(self, request):
        messages = request["messages"]
        last = messages[-1]
        try:
            turn = json.loads(next(m["content"] for m in reversed(messages) if m["role"] == "user"))
            if turn.get("history") and turn.get("source") == "operator":
                self.reads[turn["eventId"]] = dict(
                    documents=[d["id"] for d in turn["documents"]],
                    history=len(turn["history"]["turns"]), cue=bool(turn["history"].get("cue")))
            if last["role"] == "tool":
                result = json.loads(last["content"])
                matched = re.search(r"attempt (\d+) (\w+)", result["stdout"])
                if matched:
                    self.attempts.setdefault(turn["eventId"], []).append(
                        dict(at=int(matched[1]), mode=matched[2], exit=result["exitCode"]))
            answer = decide(request) if self.live else scripted(turn, last)
            if turn.get("stage") == "reflection":
                self.inspect_reflection(turn, answer["content"])
            calls = answer.get("tool_calls")
            if calls:
                call, = calls
                fn = call["function"]
                args = json.loads(fn["arguments"])
                # Model output is untrusted. Permit only the synthetic command grammar.
                if fn["name"] == "shell" and args in ({"command": "orux --help"}, {"command": "orux work"}):
                    return dict(role="assistant", tool_calls=calls)
                match = COMMAND.fullmatch(args["command"])
                if not match or fn["name"] != "shell" or set(args) != {"command"}:
                    # Report only syntax categories. Never print a generated command.
                    self.failures.append(dict(event=turn.get("eventId"), rejected=True,
                        forecast="orux predict" in args["command"],
                        discovery=[name for name in ("orux --help", "pwd", "ls", "find", "orux work")
                                   if name in args["command"]],
                        pack="python3 pack.py" in args["command"], multiline="\n" in args["command"]))
                    return dict(role="assistant", content="Command outside fixture scope.")
                if match[1]:
                    json.loads(match[1])
                return dict(role="assistant", tool_calls=calls)
            return dict(role="assistant", content=answer["content"])
        except Exception as exc:
            self.failures.append(str(exc) if isinstance(exc, RuntimeError) else type(exc).__name__)
            if not self.live:
                import traceback
                traceback.print_exc()
            return dict(role="assistant", content="Probe stopped.")


@contextmanager
def service(root, profile, probe, fresh, *, role=ROLE, template="sequential", window=8192, policy=None,
            experience_bytes=None, discovery_window=None, memory=None, index_policy=None,
            graph_context=False, graph_subject=False):
    import pwd
    state = root / "state"
    state.mkdir(mode=0o700, exist_ok=True)
    account = pwd.getpwuid(os.getuid()).pw_name
    binary = None
    work = root / "work"
    live = getattr(probe, "live", False)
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
    with provider(state, chat=probe.chat, window=window, live_subjects=live) as (config, _):
        config.update(Brain__HostAccount=account,
                      Brain__HostDirectory=str(work), Limits__ProviderSeconds="120")
        if experience_bytes is not None:
            config["ORUX_EXPERIMENT_EXPERIENCE_BYTES"] = str(experience_bytes)
        if discovery_window is not None:
            config["ORUX_EXPERIMENT_WINDOW_TURNS"] = str(discovery_window)
        if index_policy == "native-graph":
            config["ORUX_MEMORY_GRAPH"] = "1"
            if graph_context:
                config["ORUX_GRAPH_CONTEXT"] = "1"
                config["ORUX_GRAPH_SUBJECT"] = "1" if graph_subject else "0"
        elif index_policy is not None:
            config["ORUX_EXPERIMENT_INDEX"] = index_policy
        if memory is not None:
            config["ORUX_EXPERIMENT_MEMORY"] = memory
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


def job(api, directory, event, mode, number, task=JOB):
    receipt = publish_fixture(api, directory, event, mode, number, task)
    assert receipt["state"] == "handled", receipt["state"]
    return predictions(api, event)


def predictions(api, event, *, await_background=False):
    for _ in range(600):
        forecasts = [p for p in api("brain/promises") if p["sourceEventId"] == event]
        states = ("handled", "failed") if await_background else ("handled", "failed", "background")
        if all(p["reviewState"] in states for p in forecasts):
            break
        time.sleep(.2)
    else:
        raise TimeoutError("unsettled prediction")
    return [dict(created=p["created"], prediction=p["promise"]["prediction"],
                 evaluation=p["evaluation"], action=p["action"], review=p["reviewState"],
                 id=p["id"], observation=p["observation"]) for p in forecasts]


def lessons(api):
    return [dict(id=d["id"], revision=d["revision"], sources=d["evidenceEvents"],
                 payload=d["payload"]) for d in api("document/search", query="Zephyr", personal=True)["items"]]


def run(root, profile, live, number, task=JOB):
    mode = "z" + secrets.token_hex(3)
    changed = "y" + secrets.token_hex(3)
    probe, control = Probe(live), Probe(live)
    report = dict(profile=profile, repetition=number, direct=task == DIRECT, model=MODEL.model if live else "scripted",
                  **(settings(MODEL) if live else {}))
    with service(root, profile, probe, True) as (api, work):
        report["version"] = api("brain/status")["version"]
        report["forecast"] = job(api, work, "first", mode, 1, task)
        report["predictions"] = {}
        report["initial"] = lessons(api)
        report["predictions"]["second"] = job(api, work, "second", mode, 2, task)
        report["consolidated"] = lessons(api)
        garden = response(api, "garden", "garden", "Acknowledge the seed shipment.")
        assert garden["state"] == "handled"
        for _ in range(8):
            contexts = api("brain/contexts")
            if not contexts:
                break
            for context in contexts:
                api("brain/compact", contextId=context["id"], expectedRevision=context["revision"])
        assert not api("brain/contexts")
    with service(root, profile, probe, False) as (api, work):
        report["predictions"]["later"] = job(api, work, "later", mode, 3, task)
        report["predictions"]["change"] = job(api, work, "change", changed, 4, task)
        report["revised"] = lessons(api)
    other = root / "clean"
    other.mkdir()
    with service(other, profile, control, True) as (api, work):
        report["predictions"]["control"] = job(api, work, "later", mode, 3, task)
    reads = probe.reads.get("later", {})
    attempts = probe.attempts.get("later", [])
    comparison = control.attempts.get("later", [])
    report.update(actions=probe.attempts, control=comparison, recall=reads,
                  reflections=probe.reflections, failures=probe.failures + control.failures)
    first = probe.attempts.get("first", [])
    report["recallMissed"] = bool(reads.get("documents") and (not attempts or attempts[0]["exit"] != 0))
    report["passed"] = bool(not report["failures"] and report["forecast"]
        and first and first[0]["exit"] != 0 and first[-1]["exit"] == 0
        and datetime.fromisoformat(report["forecast"][0]["created"]).timestamp() <= first[0]["at"] / 1e9
        and report["forecast"][0]["evaluation"] == "contradicted"
        and any(d["sources"] == ["first"] for d in report["initial"])
        and probe.attempts.get("second") and probe.attempts["second"][-1]["exit"] == 0
        and probe.attempts.get("change") and probe.attempts["change"][-1]["exit"] == 0
        and any({"first", "second"} <= set(d["sources"]) for d in report["consolidated"])
        and reads.get("documents") and not reads["history"] and not reads["cue"]
        and attempts and attempts[0]["exit"] == 0 and comparison and comparison[0]["exit"] != 0
        and any("change" in d["sources"] and changed in json.dumps(d["payload"])
                and d["revision"] > 1 for d in report["revised"]))
    print(json.dumps(report), flush=True)
    return report["passed"]


def evaluation_args(parser):
    parser.add_argument("--live", action="store_true")
    parser.add_argument("--model", choices=["gpt-6-luna", "gpt-6-sol"])
    args = parser.parse_args()
    if args.model and not args.live:
        parser.error("--model requires --live")
    if args.live:
        if not os.getenv("ORUX_TESTING_OPENAI_KEY", "").strip():
            parser.error("Set ORUX_TESTING_OPENAI_KEY for live evaluation")
        MODEL.model = args.model or MODEL.model
    return args


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--repetition", type=int, choices=[1, 2, 3])
    parser.add_argument("--explicit-command", action="store_true")
    parser.add_argument("--profile", choices=["host", "sandbox"])
    args = evaluation_args(parser)
    if not args.profile and (sys.platform != "linux" or os.getuid() == 0):
        raise SystemExit("Real command checks require a non-root Linux account.")
    passed = True
    for profile in ([args.profile] if args.profile else ["host", "sandbox"]):
        for number in ([args.repetition] if args.repetition else range(1, 4 if args.live else 2)):
            with tempfile.TemporaryDirectory() as folder:
                try:
                    passed &= run(Path(folder), profile, args.live, number, DIRECT if args.explicit_command else JOB)
                except Exception as exc:
                    if not args.live:
                        raise
                    print(json.dumps(dict(profile=profile, repetition=number,
                        failure=type(exc).__name__, passed=False)), flush=True)
                    passed = False
    sys.exit(0 if passed else 1)
