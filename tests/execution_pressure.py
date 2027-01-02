"""Verify real commands, provider boundaries and legacy restrictions under a weekly policy."""
import json
import os
import pwd
import tempfile
from pathlib import Path

from brain import call, provider, until, wait
from workflow_invocation import host


def exercise(root, commands, profile="host", window=65536, operating=None, timeout=40,
             checkpoint=None, preference=None, **limits):
    work = root / "work"
    work.mkdir()
    policy = root / "limits.json"
    weekly = dict(tokens=10000000, models=[
        dict(provider="openai", model="check", inputBound=65536, outputBound=8192)])
    if operating is not None:
        weekly["operatingTokens"] = operating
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

    with provider(root, chat=chat, window=window) as (config, _):
        if preference:
            path = Path(config["ORUX_MODEL_PROFILES"])
            model, = json.loads(path.read_text())
            model.update(Sections=dict(preferredTokens=preference), ContextTokens=window)
            path.write_text(json.dumps([model]))
        if checkpoint:
            config["ORUX_CONTEXT_BYTES"] = str(checkpoint)
        config.update(Brain__HostAccount=pwd.getpwuid(os.getuid()).pw_name,
                      Brain__HostDirectory=str(work), ORUX_LIMITS=str(policy))
        with host(root, True, configuration=config) as api:
            api("brain/setup", profile=profile, identity="Engineer", instructions="Test.", model="check")
            api("brain/send", eventId="inspect", conversationId="task", text="Fix, test and review.")
            def completed():
                item, = api("brain/history", conversationId="task")
                if item["state"] not in ("queued", "running"):
                    return item
            receipt = until(completed, timeout)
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
            if preference:
                reports = [a["sections"] for a in attempts]
                assert all(s["preferred"] == preference for s in reports)
                assert all(s["fixedTokens"] + sum(s["after"].values()) <= s["ceiling"]
                           for s in reports)
                assert any(s["omittedBatches"] for s in reports)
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
        answer = call("search_memory", query="red")
        other = call("search_memory", query="blue")["tool_calls"][0]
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
            assert pressure["failedActivity"] == "reason" and pressure["lastFinish"] == "tool_calls", pressure
            assert pressure["lastProposal"]["names"] == ["search_memory", "search_memory"], pressure
            assert pressure["refusal"] == dict(limit=1, requested=2, unit="tools", remaining=1)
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
        if not request.get("tools") or index >= 7:
            return dict(role="assistant", content="Finished")
        if index in (4, 6):
            answer = call("progress")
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
            for snapshot in (before, after):
                assert "operatingRemainingTokens" not in snapshot and "resetAt" not in snapshot
            for key in ("inputTokens", "outputTokens"):
                assert after["progress"]["cumulative"][key] > before["progress"]["cumulative"][key]
            assert api("brain/budget")["operatingRemainingTokens"] == 200000 - len(requests) * 16
            assert after["progress"]["context"]["limit"] == 65536
            assert after["progress"]["context"]["estimatedInput"] > 0

            previous, *tools = [m for m in requests[7]["messages"] if m["role"] != "system"]
            assert len(tools) == 14
            for i, (assistant, result) in enumerate(zip(tools[::2], tools[1::2], strict=True), 1):
                assert assistant["role"] == "assistant"
                call_record, = assistant["tool_calls"]
                original, = requests[i]["messages"][-2]["tool_calls"]
                assert call_record["id"] == original["id"]
                assert call_record["function"]["name"] == original["function"]["name"]
                assert json.loads(call_record["function"]["arguments"]) == json.loads(
                    original["function"]["arguments"])
                assert result["role"] == "tool" and result["tool_call_id"] == call_record["id"]
                assert json.loads(result["content"]) == json.loads(requests[i]["messages"][-1]["content"])
            assert previous["role"] == "user"
            assert previous["content"] == "Test operation"
            assert [json.loads(requests[i]["messages"][-1]["content"])["exitCode"]
                    for i in (1, 2, 3, 4, 6)] == [17, 17, 17, 17, 0]
            api("brain/send", eventId="review", conversationId="task", text="Review the results")
            assert wait(api, "task", "review")["reply"] == "Finished"
            history = [m for m in requests[-1]["messages"] if m["role"] != "system"]
            prior, reply, current = history
            assert prior == previous
            assert not any(m.get("tool_calls") or m["role"] == "tool" for m in history)
            assert reply["role"] == "assistant" and reply["content"] == "Finished"
            assert current["role"] == "user" and current["content"] == "Review the results"


def iterations(root, count=65, preference=None):
    requests, results = exercise(root, [f"echo {i}" for i in range(count)], window=8192,
                                 checkpoint=16384, operating=100, timeout=360, preference=preference)
    for i, request in enumerate(requests):
        messages = request["messages"]
        assert "Fix, test and review." in str(messages)
        proposed = [c["id"] for m in messages for c in m.get("tool_calls", [])]
        received = [m["tool_call_id"] for m in messages if m["role"] == "tool"]
        assert proposed == received
        if i:
            assert json.loads(messages[-1]["content"])["stdout"].strip() == str(i-1)
    assert 0 < len(received) < count
    assert [r["stdout"].strip() for r in results] == [str(i) for i in range(count)]


def long_build(root):
    """Check each compiled module and the final aggregate across request reductions."""
    commands = [f"echo 'value={i}' >m{i}.py && python3 -m py_compile m{i}.py && echo {i}"
                for i in range(200)]
    commands.append("""python3 -c 'import importlib,sys; sys.path.insert(0,"."); print(sum(importlib.import_module("m"+str(i)).value for i in range(200)))'""")
    requests, observations = exercise(root, commands, operating=1000, timeout=240)
    assert len(requests) == 202
    assert all(o["exitCode"] == 0 for o in observations)
    assert [o["stdout"].strip() for o in observations] == [str(i) for i in range(200)] + ["19900"]


def interrupted(root, profile):
    """Yield after reproducing a failure, serve urgent work, then resume after restart."""
    import sqlite3
    from datetime import datetime, timedelta, timezone
    from weekly import configure
    from workflow_invocation import state_directory

    work = root / "project"
    work.mkdir()
    repair_reply = "Fixed and reviewed. LambdaCheck tests need PYTHONPATH=src."
    reason = "Reproduced the broken sum. Inspect the failing test before patching."
    setup = [
        "mkdir src tests && echo started >>marker",
        "printf 'def total(xs): return sum(xs) - 1\\n' >src/report.py",
        "printf 'from report import total\\nassert total([1,2]) == 3\\n' >tests/check.py",
        "PYTHONPATH=src python3 tests/check.py",
    ]
    review = [
        "cat marker tests/check.py src/report.py",
        "sed -i 's/) - 1/)/' src/report.py",
        "python3 -c 'print(\"x\"*70000)' && python3 -m compileall -f src tests",
        "PYTHONPATH=src python3 tests/check.py && cat src/report.py",
    ]
    observed = []
    outcomes = []
    resumed = []

    def chat(request):
        messages = request["messages"]
        users = [m["content"] for m in messages if m["role"] == "user"]
        event = {"Repair the sum.": "repair", "Confirm receipt": "urgent",
                 "Run LambdaCheck tests.": "later"}[users[-1]]
        turn = next((json.loads(text.removeprefix("Resumption evidence: "))
                     for text in users[:-1] if text.startswith("Resumption evidence: ")), {})
        assert bool(turn) == any(m["role"] == "system" and "Check resumption evidence" in m["content"]
                                 for m in messages)
        observed.append(event)
        last = messages[-1]
        if event == "urgent":
            return dict(role="assistant", content="Acknowledged")
        if event == "later":
            if last["role"] != "tool":
                return call("search_memory", query="LambdaCheck")
            if last["tool_call_id"] == "call_search_memory":
                card, = json.loads(json.loads(last["content"])["value"])["cards"]
                return call("read_memory", ids=[card["id"]])
            if last["tool_call_id"] == "call_read_memory":
                lesson = json.loads(last["content"])["value"]
                assert "PYTHONPATH=src" in lesson
                return call("shell", command="PYTHONPATH=src python3 tests/check.py")
            assert json.loads(last["content"])["exitCode"] == 0
            return dict(role="assistant", content="Passed")
        if last["role"] == "tool":
            outcomes.append(json.loads(last["content"]))
        elif turn.get("continuation"):
            resumed.append(turn)
        continuing = turn.get("continuation") == reason
        commands = review if continuing else setup
        position = sum(m["role"] == "tool" for m in messages)
        if position < len(commands):
            answer = call("shell", command=commands[position])
            answer["tool_calls"][0]["id"] += str(len(observed))
            return answer
        if continuing:
            return dict(role="assistant", content=repair_reply)
        wake = datetime.now(timezone.utc) + timedelta(hours=1)
        return dict(role="assistant", content=json.dumps(dict(
            disposition="deferred", reason=reason, wake=wake.isoformat())))

    with provider(root, chat=chat, window=65536) as (base, requests):
        base.update(Brain__HostAccount=pwd.getpwuid(os.getuid()).pw_name,
                    Brain__HostDirectory=str(work))
        config = configure(root, base, tokens=None, gbp=None, operatingTokens=1000000)
        with host(root, True, configuration=config) as api:
            api("brain/setup", profile=profile, model="check", identity="Developer", instructions="Test.")
            api("brain/send", conversationId="dev", eventId="repair", text="Repair the sum.")
            first = wait(api, "dev", "repair", "deferred")
            assert first["reason"] == reason and outcomes[-1]["exitCode"] == 1
            api("brain/send", conversationId="interrupt", eventId="urgent", text="Confirm receipt")
            assert wait(api, "interrupt", "urgent")["reply"] == "Acknowledged"
        with sqlite3.connect(state_directory(root) / "orux.db") as db:
            db.execute("UPDATE brain_inbox SET wake='2000-01-01T00:00:00Z' WHERE event='repair'")
        with host(root, True, configuration=config) as api:
            until(lambda: api("brain/history", conversationId="dev")[0]["state"] == "handled")
            assert wait(api, "dev", "repair")["reply"] == repair_reply
            continuation, = resumed
            assert continuation["continuation"] == reason
            evidence = continuation["budgetProgress"]
            assert evidence["runId"] == first["runId"]
            assert [t["exitCode"] for t in evidence["tools"]] == [0, 0, 0, 1]
            assert len(outcomes) == 8 and outcomes[4]["stdout"].count("started") == 1
            assert outcomes[6]["truncated"] and outcomes[6]["exitCode"] == 0
            assert "return sum(xs)\n" in outcomes[7]["stdout"] and outcomes[7]["exitCode"] == 0
            api("brain/send", conversationId="fresh", eventId="later", text="Run LambdaCheck tests.")
            assert wait(api, "fresh", "later")["reply"] == "Passed"
            assert observed == ["repair"] * 5 + ["urgent"] + ["repair"] * 5 + ["later"] * 4
            assert api("brain/budget")["usedTokens"] == len(requests) * 16 == 240
            print(profile, "deferred repair, urgent response, restart, review and later recall passed")


if __name__ == "__main__":
    import argparse
    parser = argparse.ArgumentParser()
    parser.add_argument("--long-build", action="store_true")
    parser.add_argument("--host-only", action="store_true")
    args = parser.parse_args()
    if args.long_build:
        with tempfile.TemporaryDirectory() as folder:
            long_build(Path(folder))
        raise SystemExit(0)
    for profile in (("host",) if args.host_only else ("host", "sandbox")):
        with tempfile.TemporaryDirectory() as folder:
            interrupted(Path(folder), profile)
    checks = [judgement, rejected_batch, lambda p: development(p, "host"), limits, stuck,
              progress, iterations]
    if not args.host_only:
        checks.append(lambda p: development(p, "sandbox"))
    for check in checks:
        with tempfile.TemporaryDirectory() as folder:
            check(Path(folder))
