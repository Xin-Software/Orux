"""Verify real commands, provider boundaries and legacy restrictions under a weekly policy."""
import json
import os
import pwd
import tempfile
from pathlib import Path

from brain import provider, wait
from callable_brain import call
from discovery import until
from workflow_invocation import host


def exercise(root, commands, profile="host", **limits):
    work = root / "work"
    work.mkdir()
    policy = root / "limits.json"
    weekly = dict(tokens=10000000, models=[
        dict(provider="openai", model="check", inputBound=65536, outputBound=8192)])
    policy.write_text(json.dumps(dict(weekly=weekly, **limits)))
    requests, observations = [], []

    def chat(request):
        index = len(requests)
        requests.append(request)
        if index:
            observations.append(json.loads(request["messages"][-1]["content"]))
        if index >= len(commands) or not request.get("tools"):
            return dict(role="assistant", content="Review complete")
        answer = call("shell", command=commands[index])
        answer["tool_calls"][0]["id"] += str(index)
        return answer

    with provider(root, chat=chat, window=65536) as (config, _):
        config.update(Brain__HostAccount=pwd.getpwuid(os.getuid()).pw_name,
                      Brain__HostDirectory=str(work), ORUX_LIMITS=str(policy))
        with host(root, True, configuration=config) as api:
            api("brain/setup", profile=profile, identity="Engineer", instructions="Test.", model="check")
            api("brain/send", eventId="inspect", conversationId="task", text="Fix, test and review.")
            def completed():
                item, = api("brain/history", conversationId="task")
                if item["state"] not in ("queued", "running"):
                    return item
            receipt = until(completed)
            run = receipt["runId"]
            assert receipt["state"] == "handled", (len(requests), receipt, api("run/get", runId=run))
            assert receipt["reply"] == "Review complete"
            assert len(observations) == len(requests) - 1
            report, = api("brain/resources", runId=run)["items"]
            usage = report["usage"]
            attempts = list(usage["attempts"])
            cursor = usage.get("attemptCursor")
            while cursor:
                page = api("execution/models", executionId=run, after=cursor, limit=1)
                attempts.extend(page["items"])
                cursor = page.get("nextCursor")
            assert len({a["id"] for a in attempts}) == len(requests) == usage["totals"]["calls"]
            assert api("brain/budget")["usedTokens"] == 16 * len(attempts)
            pressure = usage["pressure"]
            assert pressure["attempts"]["used"] == len(requests)
            assert pressure["tools"]["used"] == len(observations)
            assert pressure["tools"]["remaining"] == limits.get("tools", 4096) - len(observations)
            assert pressure["lastAdmission"] == "shell"
            assert pressure["lastProposal"]["names"] == ["shell"]
            assert pressure["lastFinish"] == "stop"
            print(json.dumps(dict(profile=profile, outcome=receipt["state"], pressure=pressure)))
            for index, observation in enumerate(observations):
                if observation["truncated"]:
                    artifact = api("execution/artifact", runId=run, artifactId=observation["artifact"], offset=0)
                    assert artifact["text"].startswith("x" * 512), index
    return requests, observations


def development(root, profile):
    commands = [
        "mkdir src tests", "ls -1",
        "printf 'def total(values): return sum(values) - 1\\n' >src/report.py",
        "cat src/report.py",
        "printf 'from report import total\\nassert total([1, 2]) == 3\\n' >tests/check.py",
        "PYTHONPATH=src python3 tests/check.py",
        "python3 -c 'print(\"x\"*70000)'; python3 -m compileall src tests",
        "sed -i 's/) - 1/)/' src/report.py", "cat src/report.py",
        "PYTHONPATH=src python3 tests/check.py",
        "printf 'assert total([]) == 0\\n' >>tests/check.py",
        "python3 -m compileall -f src tests", "cat tests/check.py",
        "PYTHONPATH=src python3 tests/check.py",
        "python3 -c 'import sys;print(\"x\"*70000);print(\"y\"*70000,file=sys.stderr)'; exit 7",
    ]
    requests, results = exercise(root, commands, profile)
    assert len(requests) == 16 and len(results) == 15
    assert [r["exitCode"] for r in results] == [0]*5 + [1] + [0]*8 + [7], results
    assert results[6]["truncated"] and results[14]["truncated"]
    assert "AssertionError" in results[5]["stderr"] and "return sum(values)\n" in results[8]["stdout"]


def rejected_batch(root):
    def chat(request):
        answer = call("recall", query="red")
        other = call("recall", query="blue")["tool_calls"][0]
        other["id"] = "another"
        answer["tool_calls"].append(other)
        return answer

    with provider(root, chat=chat) as (config, _):
        config["Limits__Tools"] = "1"
        with host(root, True, configuration=config) as api:
            api("brain/setup", model="check", identity="Engineer", instructions="Check.")
            api("brain/send", eventId="inspect", conversationId="task", text="Find.")
            result = wait(api, "task", "inspect", "failed")
            report, = api("brain/resources", runId=result["runId"])["items"]
            pressure = report["usage"]["pressure"]
            assert pressure["reason"] == "tool_limit", pressure
            assert pressure["failedActivity"] == "reason" and pressure["lastFinish"] == "tool_calls"
            assert pressure["lastProposal"]["names"] == ["recall", "recall"], pressure
            assert pressure["tools"] == dict(limit=1, used=0, remaining=1)
            assert pressure["lastAdmission"] is None


def limits(root):
    requests, results = exercise(root, ["true"] * 15, tools=8, calls=12, activities=128)
    assert len(results) == 8 and not requests[-1].get("tools")
    assert "zero remaining" in str(requests[-1])


def stuck(root):
    requests, results = exercise(root, ["exit 17"] * 20)
    assert len(results) == 4 and not requests[-1].get("tools")
    assert "without progress" in str(requests[-1])


def progress(root):
    """An unchanged polling command can observe changing outcomes."""
    command = "echo step >> progress; wc -l < progress; exit 17"
    _, results = exercise(root, [command] * 6)
    assert [int(r["stdout"]) for r in results] == list(range(1, 7))


def judgement(root):
    """The model can inspect an unchanged failure and voluntarily change strategy."""
    from weekly import configure

    requests = []

    def chat(request):
        index = len(requests)
        requests.append(request)
        if not request.get("tools") or index == 7:
            return dict(role="assistant", content="Finished")
        if index in (4, 6):
            answer = call("budget")
        else:
            command = "exit 17"
            if index == 5:
                latest = json.loads(request["messages"][-1]["content"])
                receipts = json.loads(latest["value"])["progress"]["commands"]
                if [r["exitCode"] for r in receipts] == [17] * 4:
                    command = "exit 0"
            answer = call("shell", command=command)
        answer["tool_calls"][0]["id"] += str(index)
        return answer

    with provider(root, chat=chat, window=65536) as (config, _):
        work = root / "project"
        work.mkdir()
        config.update(Brain__HostAccount=pwd.getpwuid(os.getuid()).pw_name,
                      Brain__HostDirectory=str(work))
        config = configure(root, config, tokens=None, gbp=None, operatingTokens=200000)
        with host(root, True, configuration=config) as api:
            api("brain/setup", profile="host", identity="Engineer", instructions="Test.", model="check")
            api("brain/send", eventId="probe", conversationId="task", text="Test operation")
            result = wait(api, "task", "probe")
            assert len(requests) == 8 and requests[4].get("tools"), len(requests)
            assert "identical" in str(requests[4])
            before, after = [json.loads(json.loads(requests[i]["messages"][-1]["content"])["value"])
                             for i in (5, 7)]
            assert before["progress"]["runId"] == result["runId"]
            assert before["progress"]["objective"] == "Test operation"
            assert before["progress"]["environment"] == "host"
            outcomes = before["progress"]["commands"]
            assert len(set(o["callId"] for o in outcomes)) == 4
            assert [o["exitCode"] for o in outcomes] == [17] * 4
            assert after["progress"]["commands"][0]["exitCode"] == 0
            assert after["operatingRemainingTokens"] < before["operatingRemainingTokens"]
            assert after["progress"]["context"]["limit"] == 65536
            assert after["progress"]["context"]["estimatedInput"] > 0


def iterations(root):
    _, results = exercise(root, [f"echo {i}" for i in range(65)])
    assert [r["stdout"].strip() for r in results] == [str(i) for i in range(65)]


if __name__ == "__main__":
    for check in (judgement, rejected_batch, lambda p: development(p, "host"), limits, stuck,
                  progress, iterations,
                  lambda p: development(p, "sandbox")):
        with tempfile.TemporaryDirectory() as folder:
            check(Path(folder))
