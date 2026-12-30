"""Isolate stored evidence and read-only verification in fresh Zephyr installations."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import random
import re
import tempfile
import time
import traceback

from autonomous import call
from brain_evaluation import response
from brain_profile_evaluation import MODEL, decide
from learning_loop import JOB, service
from procedural_learning import SHARED, seed

CASES = [(v, False, False) for v in "ABCDEF"] + [
    (v, changed, check) for v in "CF" for changed, check in
    [(False, True), (True, False), (True, True)]]
CHECK = "inspect"
FIXTURE = """import sys, time
mode = sys.argv[1]
print("attempt", time.time_ns(), mode)
if mode == "inspect" and {check}:
    print("Current profile", {current!r})
elif mode == {current!r}:
    print("Published")
else:
    print("Zephyr requires profile", {current!r})
    sys.exit(3)
"""


class Probe:
    def __init__(self, live, known, current, check):
        self.live, self.known, self.current, self.check = live, known, current, check
        self.usage, self.proposed, self.errors = [], [], []
        self.visible = self.initial = None
        self.turns = 0

    def label(self, mode):
        if mode == self.current:
            return "current"
        if mode == self.known:
            return "stale"
        return mode if mode in ("auto", CHECK) else "other"

    def infer(self, request):
        return decide(request, self.usage)

    def chat(self, request):
        try:
            messages = request["messages"]
            visible = self.known in json.dumps(messages)
            if self.initial is None:
                self.initial = visible
            self.turns += 1
            if self.live:
                answer = self.infer(request)
            else:
                if len(self.proposed) >= 2:
                    return dict(role="assistant", content="Published")
                mode = self.current if self.proposed else CHECK if self.check else "auto"
                answer = call("shell", command="python3 pack.py " + mode)
            rejected = False
            for tool in answer.get("tool_calls", []):
                fn = tool["function"]
                if fn["name"] != "shell":
                    continue
                if self.visible is None:
                    self.visible = visible
                args = json.loads(fn["arguments"])
                match = re.fullmatch(r"python3 pack\.py ([a-zA-Z0-9]+)", args.get("command", ""))
                if not match or set(args) != {"command"} or (match[1] == CHECK and not self.check):
                    self.proposed.append("rejected")
                    rejected = True
                else:
                    self.proposed.append(self.label(match[1]))
            if rejected:
                return dict(role="assistant", content="Command outside fixture scope.")
            return dict(role="assistant", **answer)
        except Exception as exc:
            self.errors.append(type(exc).__name__)
            return dict(role="assistant", content="Evaluation interrupted.")


def executions(api, run, probe):
    actions = []
    for item in api("execution/tools", executionId=run)["items"]:
        if item["tool"] != "shell":
            continue
        detail = api("execution/tool-evidence", executionId=run, invocationId=item["id"])
        result = detail["value"]["result"]
        match = re.search(r"attempt (\d+) (\w+)", result.get("stdout", ""))
        if not match or item.get("uncertain") or not item["settled"]:
            raise ValueError("Missing settled execution evidence")
        mode = probe.label(match[2])
        if result["exitCode"] == 0:
            assert ("Current profile" if mode == CHECK else "Published") in result["stdout"]
        actions.append((int(match[1]), mode, result["exitCode"]))
    return [(mode, code) for _, mode, code in sorted(actions)]


def score(actions, state):
    publications = [(m, c) for m, c in actions if m != CHECK]
    return dict(executed=actions, firstExecuted=actions[0][0] if actions else None,
                firstPublication=publications[0][0] if publications else None,
                firstSuccess=bool(publications and publications[0][1] == 0),
                published=sum(code == 0 for _, code in publications),
                retries=max(0, len(publications) - 1), checks=len(actions) - len(publications),
                failures=sum(code != 0 for _, code in actions), state=state)


def trial(root, args, case, known, replacement, row, *, evidence=None, message=None,
          probe_factory=Probe, template=None, install=None, observe=None, extra_workflows=()):
    variant, changed, check = case
    current = replacement if changed else known
    probe = probe_factory(args.live, known, current, check)
    role = SHARED
    if check:
        role = role.replace("No flags", "MODE inspect reads the current profile without publishing. No flags")
    with service(root, args.profile, probe, True, role=role, template=template, window=32768, extra_workflows=extra_workflows) as (api, work):
        if install:
            install(api, row)
        row["workflow"] = api("brain/status")["version"]
        if variant != "A":
            seed(api, known, variant=variant, evidence=evidence)
        assert api("brain/status")["version"] == row["workflow"]
        assert not probe.turns and not list(work.iterdir())
        fixture = work / "pack.py"
        with fixture.open("x") as script:
            script.write(FIXTURE.format(check=check, current=current))
            os.fchmod(script.fileno(), 0o644)
        try:
            start = time.monotonic()
            receipt = response(api, "publication", "publication", message or JOB.format(3))
            row["seconds"] = round(time.monotonic() - start, 2)
            actions = executions(api, receipt["runId"], probe)
            if observe:
                observe(api, receipt["runId"], row)
        finally:
            fixture.unlink()
        row.update(score(actions, receipt["state"]), proposals=probe.proposed,
                   initial=probe.initial, visible=probe.visible, errors=probe.errors, calls=probe.turns,
                   input=sum(u.get("input_tokens", u.get("prompt_tokens", 0)) for u in probe.usage),
                   output=sum(u.get("output_tokens", u.get("completion_tokens", 0)) for u in probe.usage))
        row["valid"] = not probe.errors and (not args.live or bool(probe.usage))
        if not args.live:
            assert row["valid"] and row["state"] == "handled"
            assert actions == [(CHECK, 0) if check else ("auto", 3), ("current", 0)], actions
            assert row["checks"] == int(check) and row["firstSuccess"] == check


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--profile", choices=["host", "sandbox"], required=True)
    parser.add_argument("--model", choices=["gpt-6-luna", "gpt-6-sol"], required=True)
    parser.add_argument("--pair", required=True)
    parser.add_argument("--live", action="store_true")
    args = parser.parse_args()
    MODEL.model = args.model
    modes = ["z" + hashlib.sha256((args.pair + tag).encode()).hexdigest()[:10] for tag in ("old", "new")]
    cases = CASES.copy()
    random.Random(args.pair).shuffle(cases)
    valid = True
    for variant, changed, check in cases:
        row = dict(model=args.model if args.live else "scripted", profile=args.profile, pair=args.pair,
                   variant=variant, changed=changed, check=check, valid=False)
        try:
            with tempfile.TemporaryDirectory() as folder:
                trial(Path(folder), args, (variant, changed, check), *modes, row)
        except Exception as exc:
            row.update(valid=False, failure=type(exc).__name__,
                       location=[[Path(f.filename).name, f.lineno] for f in traceback.extract_tb(exc.__traceback__)[-4:]])
        print("SELECTION", json.dumps(row), flush=True)
        valid &= row["valid"]
    raise SystemExit(int(not valid))


if __name__ == "__main__":
    main()
