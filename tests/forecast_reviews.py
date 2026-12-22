"""Check pre-effect forecasting and internal late review through the real brain."""
import json
import os
import sys
from pathlib import Path
import tempfile
from threading import Event
import time

from brain import provider, wait
from brain_profiles import Scenario, SETUP
from commitments import delivered, send
from discovery import until
from workflow_invocation import host, publish, typed_graph, ret


def settled(api, key, expected):
    for _ in range(240):
        item, = api("brain/promises", id=key)
        if item.get("evaluation") == expected:
            return item
        time.sleep(.05)
    raise AssertionError(item)


def callable_prediction(root, invalid=False):
    from callable_brain import call
    review = []
    repairs = []

    def chat(request):
        messages = request["messages"]
        assert all(t["function"]["name"] != "shell" for t in request.get("tools", []))
        if messages[-1]["role"] == "tool":
            receipt = json.loads(messages[-1]["content"])
            assert receipt["outcome"] == "done"
            saved = json.loads(receipt["value"])
            assert saved["id"] == "planned" and saved["promise"]["prediction"] == "Build succeeds"
            return dict(role="assistant", content="Waiting")
        turn = json.loads(messages[-1]["content"])
        if turn.get("stage") in ("prediction", "correction"):
            if turn["stage"] == "prediction":
                assert turn["source"] == "discovery" and not request.get("tools")
                review.append(turn["obligation"])
                if invalid:
                    return dict(role="assistant", content="Maybe")
            else:
                assert not request.get("tools")
                repairs.append(turn["reason"])
                assert turn["obligation"] == review[0]
            result = dict(evaluation="contradicted", explanation="Build failed")
            return dict(role="assistant", content=json.dumps(result))
        if turn["eventId"] == "start":
            return call("predict", id="planned", eventId="result", objective="Build",
                        prediction="Build succeeds", criteria="Green tests", confidence=80)
        if turn["eventId"] == "result":
            prediction, = turn["predictions"]
            assert prediction["id"] == "planned"
            assert prediction["forecast"]["prediction"] == "Build succeeds"
        return dict(role="assistant", content="Received")

    with provider(root, chat=chat) as (config, _):
        with host(root, True, configuration=config) as api:
            api("brain/setup", profile="none", **SETUP)
            assert send(api, "start", "Plan")["reply"] == "Waiting"
            first, = api("brain/promises", id="planned")
            assert first["state"] == "open"
        with host(root, True, configuration=config) as api:
            for _ in range(2):
                send(api, "result", "Build failed", "another")
            assert not review
            api("brain/discovery-install")
            assert not review
            api("brain/discovery-control", action="resume")
            final = settled(api, "planned", "contradicted")
            assert final["state"] == "reviewed" and final["reviewRunId"]
            queued = api("brain/discovery")["items"]
            checks = [q for q in queued if q["reason"] == "prediction"]
            assert len(checks) == 1 and checks[0]["runId"] == final["reviewRunId"], queued
            resource, = api("brain/resources", runId=final["reviewRunId"])["items"]
            assert resource["execution"]["layer"] == "discovery"
            assert resource["usage"]["toolCalls"] == 0
            assert final["promise"] == first["promise"] and not final["delivery"]
            assert len(review) == 1 and review[0]["observation"]["eventId"] == "result"
            assert repairs == (["invalid_prediction_output"] if invalid else [])


def experiment_deadline(root):
    reviews = []
    prompts = {}

    def respond(turn):
        if turn.get("stage") == "prediction":
            assert turn["source"] == "discovery"
            reviews.append(turn["obligation"])
            outcome = "confirmed" if reviews[-1].get("observation") else "unknown"
            return json.dumps(dict(evaluation=outcome, explanation="Checked evidence"))
        prompts[turn["eventId"]] = turn.get("predictions", [])
        return "OK"

    with provider(root, respond=respond) as (config, _):
        with host(root, True, configuration=config) as api:
            api("brain/setup", profile="none", **SETUP)
            api("brain/discovery-install", intake="agent")
            send(api, "start", "Check build")
            proposal = dict(kind="expectation", objective="Build", criteria="Tests pass",
                            prediction="Success", confidence=90, eventId="outcome",
                            reviewAt="2020-01-01T00:00:00Z")
            api("brain/promise", id="trial", sourceEventId="start", promise=proposal)
            until(lambda: api("brain/promises", id="trial")[0]["reviewState"] == "background")
            api("brain/focus", conversationId="garden", contextId="plants", objective="Plants")
            send(api, "garden", "Other subject", "garden")
            assert not prompts["garden"] and not reviews
            api("brain/discovery-control", action="resume")
            until(lambda: api("brain/promises", id="trial")[0]["state"] == "reviewed")
            assert not api("brain/promises", id="trial")[0].get("evaluation")
            assert len(reviews) == 1 and not reviews[0].get("observation")
        with host(root, True, configuration=config) as api:
            send(api, "outcome", "Tests passed", "other")
            assert [p["id"] for p in prompts["outcome"]] == ["trial"]
            final = settled(api, "trial", "confirmed")
            assert final["reviewRunId"] != final["reconsiderationRunId"]
            assert not final["delivery"] and len(reviews) == 2
            send(api, "after", "Continue")
            assert not prompts["after"]
            assert [e["eventId"] for e in api("brain/history", conversationId="original")] == [
                "start", "after"]
            api("brain/discovery-control", action="pause")
            api("brain/promise", id="cancel", sourceEventId="after", promise=proposal)
            until(lambda: api("brain/promises", id="cancel")[0]["reviewState"] == "background")
            api("brain/release", id="cancel")
            item = next(x for x in api("brain/discovery")["items"] if x["origin"] == "after")
            assert item["state"] == "discarded"
            api("brain/promise", id="manual", sourceEventId="after", promise=proposal)
            until(lambda: api("brain/promises", id="manual")[0]["observation"])
            result = api("brain/evaluate", id="manual", outcome="confirmed")
            assert result["state"] == "reviewed" and result["evaluation"] == "confirmed"
            assert result["reviewState"] == "discarded" and not result["reviewRunId"]


def late(root):
    seen = []
    started, resume = Event(), Event()

    def respond(turn):
        if turn.get("stage") == "attention":
            return "{}"
        if turn.get("stage") != "prediction":
            return "OK"
        evidence = turn["obligation"].get("observation")
        seen.append(evidence)
        if not evidence and turn["obligation"]["id"] == "inflight":
            started.set()
            assert resume.wait(15)
        if evidence and evidence["message"] == "Invalid":
            return "not json"
        judgement = "unknown" if not evidence else (
            "confirmed" if evidence["message"] == "Passed" else "contradicted")
        return json.dumps(dict(explanation="Checked the run", evaluation=judgement))

    with provider(root, respond=respond) as (config, _):
        with host(root, True, configuration=config) as api:
            api("brain/setup", template="sequential", **SETUP)
            assert api("brain/discovery-install", intake="automatic")["paused"]
            api("brain/focus", conversationId="original", contextId="builds", objective="Build")
            send(api, "deadline", "Predict success")
            proposal = dict(objective="Check build", criteria="Tests passed",
                            prediction="Success", confidence=90, eventId="build",
                            reviewAt="2020-01-01T00:00:00Z")
            api("brain/promise", id="deadline", promise=proposal)
            original = delivered(api, "deadline")
            assert not original.get("evaluation") and seen == [None]
            for _ in range(3):
                ctx = next(c for c in api("brain/contexts") if c["id"] == "builds")
                api("brain/compact", contextId="builds", expectedRevision=ctx["revision"])
            assert not api("brain/contexts")
        with host(root, True, configuration=config) as api:
            for _ in range(2):
                send(api, "build", "Failed", "other")
            result = settled(api, "deadline", "contradicted")
            assert result["delivery"] == original["delivery"]
            assert result["reviewRunId"] == original["reviewRunId"]
            assert result["reconsiderationRunId"] != original["reviewRunId"]
            assert len(api("brain/history", conversationId="original")) == 2
            assert len(seen) == 2 and seen[1]["eventId"] == "build", seen
            late_item, = [q for q in api("brain/discovery")["items"] if q["reason"] == "observation"]
            assert late_item["origin"] == "deadline" and late_item["subject"] == "builds"
            assert late_item["state"] == "pending"
            for name in ("Passed", "Withdrawn", "Invalid"):
                api("brain/promise", id=name, sourceEventId="deadline",
                    promise=dict(proposal, eventId=name + "-result"))
                delivered(api, name)
                if name == "Withdrawn":
                    api("brain/release", id=name)
                send(api, name + "-result", name, "other")
            assert settled(api, "Passed", "confirmed")["delivery"] == " review Passed"
            send(api, "barrier", "Check")
            record, = api("brain/promises", id="Withdrawn")
            assert record["state"] == "released" and not record.get("reconsiderationRunId")
            record, = api("brain/promises", id="Invalid")
            assert record["reconsiderationState"] == "failed" and not record.get("evaluation"), record
            assert len([e for e in seen if e and e["message"] == "Invalid"]) == 2

            # The result arrives while the earlier report is waiting for the model.
            count = len(seen)
            api("brain/promise", id="inflight", sourceEventId="deadline",
                promise=dict(proposal, eventId="received"))
            try:
                assert started.wait(15)
                for _ in range(2):
                    api("brain/send", eventId="received", conversationId="other", text="Passed")
            finally:
                resume.set()
            item = settled(api, "inflight", "confirmed")
            assert item["reconsiderationState"] == "handled"
            assert item["delivery"] == " review inflight"
            assert len(seen) == count + 2 and seen[-1]["eventId"] == "received"

            # Matching evidence and deadline are both available on the first pass.
            api("brain/promise", id="together", sourceEventId="deadline",
                promise=dict(proposal, eventId="received"))
            item = settled(api, "together", "confirmed")
            assert not item.get("reconsiderationRunId")
            assert len(seen) == count + 3


def actions(root, profile):
    import pwd

    class Agent(Scenario):
        def chat(self, request):
            last = request["messages"][-1]
            if last["role"] != "tool":
                turn = json.loads(last["content"])
                if turn.get("stage") == "prediction":
                    observation = turn["obligation"]["observation"]
                    expected = turn["obligation"]["promise"]["prediction"] == "Success"
                    passed = observation.get("exitCode", -1) == 0
                    if observation.get("runId"):
                        passed = observation["state"] == "completed"
                    result = "confirmed" if passed == expected else "contradicted"
                    return dict(role="assistant", content=json.dumps(dict(
                        evaluation=result, explanation="Checked exit code")))
            return super().chat(request)

    scenario = Agent()
    with provider(root, chat=scenario.chat) as (config, _):
        config.update(Brain__HostAccount=pwd.getpwuid(os.getuid()).pw_name,
                      Brain__HostDirectory=str(root))
        with host(root, True, configuration=config) as api:
            api("brain/setup", template="sequential", profile=profile, **SETUP)
            proposal = dict(id="expect", objective="Build", criteria="Exit zero",
                            prediction="Success", confidence=95)
            def predict(**changes):
                return "orux predict '" + json.dumps(dict(proposal, **changes)) + "' >/dev/null && "

            selected = next(x for x in api("brain/profiles") if x["profile"] == profile)
            directory = Path(selected["directory"])
            scenario.commands["try"] = predict() + (
                "touch ready && while ! test -e go; do sleep .05; done; echo ran > effect")
            api("brain/send", conversationId="data", eventId="try", text="Try")
            for _ in range(240):
                if (directory / "ready").exists():
                    break
                time.sleep(.05)
            try:
                assert (directory / "ready").exists(), scenario.results
                before, = api("brain/promises", id="expect")
                assert before["state"] == "open" and not (directory / "effect").exists()
            finally:
                (directory / "go").touch()
            wait(api, "data", "try")
            result = settled(api, "expect", "confirmed")
            assert result["observation"]["callId"] == before["action"]["callId"]
            assert before["created"] == result["created"] <= result["observed"]
            scenario.execute(api, "ok", predict(id="good", prediction="Failure") + "true")
            settled(api, "good", "contradicted")
            scenario.commands["error"] = predict(id="bad") + "exit 7"
            send(api, "error", "Fail", "data")
            assert settled(api, "bad", "contradicted")["observation"]["exitCode"] == 7

            # The Shell result belongs to diagnostics. The build failed earlier.
            build = predict(id="build", target="effect") + (
                "{ (exit 7); code=$?; "
                """orux observe '{"id":"build","exitCode":'"$code"'}' >/dev/null && echo checked; }""")
            assert scenario.execute(api, "inspect", build) == "checked"
            result = settled(api, "build", "contradicted")
            assert result["observation"]["exitCode"] == 7
            assert result["observation"]["reported"] is True
            graph = typed_graph("proof", [ret("end", "ports.entry.done")])
            version = publish(api, graph)["basis"]
            task = dict(workflow="proof", version=version)
            api("brain/permit", **task, enabled=True)
            params = dict(task, key="review", input=dict(value="Test"))
            command = predict(id="review", key="review") + "orux delegate '" + json.dumps(params) + "'"
            receipt = json.loads(scenario.execute(api, "submit", command))
            result = settled(api, "review", "confirmed")
            assert result["observation"]["runId"] == receipt["runId"] == result["action"]["runId"]
            assert result["promise"]["action"]["key"] == "review"
            # An admission rejection remains a distinct attempt, even with the same key.
            retry = dict(params, key="repeat")
            reject = "orux delegate '" + json.dumps(dict(retry, workflow="missing")) + "'"
            accept = "orux delegate '" + json.dumps(retry) + "'"
            attempts = predict(id="attempt1", key="repeat") + reject + " || "
            attempts += predict(id="attempt2", key="repeat") + accept
            child = json.loads(scenario.execute(api, "repeat", attempts))["runId"]
            first, = api("brain/promises", id="attempt1")
            assert first["action"]["state"] == "not_admitted", first
            assert not first["action"].get("runId")
            second = settled(api, "attempt2", "confirmed")
            assert second["action"]["runId"] == child
            api("brain/permit", **task, enabled=False)
            scenario.commands["reject"] = command.replace('"id": "review"', '"id": "deny"')
            send(api, "reject", "Denied", "data")
            result = settled(api, "deny", "contradicted")
            assert result["action"]["state"] == "not_admitted"


def interruption(root, admitted):
    import pwd
    scenario = Scenario()
    with provider(root, chat=scenario.chat) as (config, _):
        config.update(Brain__HostAccount=pwd.getpwuid(os.getuid()).pw_name,
                      Brain__HostDirectory=str(root))
        with host(root, True, configuration=config) as api:
            api("brain/setup", template="sequential", profile="host", **SETUP)
            version = publish(api, typed_graph("job", [ret("end", "ports.entry.done")]))["basis"]
            permit = dict(workflow="job", version=version)
            api("brain/permit", **permit, enabled=True)
            prediction = dict(id="forecast", key="job", objective="Test", criteria="Completed",
                              prediction="Success", confidence=90)
            task = dict(permit, key="job", input=dict(value="Test"))
            pause = "echo once >> ready; sleep 20"
            invoke = "orux delegate '" + json.dumps(task) + "' >receipt"
            steps = (invoke, pause) if admitted else (pause, invoke)
            scenario.commands["submit"] = "set -e; orux predict '" + json.dumps(prediction) + "'; " + "; ".join(steps)
            message = dict(conversationId="data", eventId="submit", text="Start")
            api("brain/send", **message)
            for _ in range(240):
                if (root / "ready").exists():
                    break
                time.sleep(.05)
            item, = api("brain/promises", id="forecast")
            assert (root / "ready").exists() and bool(item["action"].get("runId")) == admitted
        with host(root, True, configuration=config) as api:
            pending = wait(api, "data", "submit", "uncertain")
            assert api("brain/send", **message)["runId"] == pending["runId"]
            result, = api("brain/promises", id="forecast")
            assert result["created"] == item["created"]
            children = api("brain/subscriptions", conversationId="data")
            assert len(children) == int(admitted)
            if admitted:
                receipt = json.loads((root / "receipt").read_text())
                assert receipt["runId"] == children[0]["runId"] == result["action"]["runId"]
            else:
                assert result["action"]["state"] == "uncertain", result
                assert not result.get("evaluation")
            assert (root / "ready").read_text() == "once\n"


def final_command(root):
    """A local Shell result returns inside the same agent turn, without a workflow resume."""
    from callable_brain import call
    from learning_loop import service

    class Probe:
        requests = []

        def chat(self, request):
            self.requests.append(request)
            if len(self.requests) <= 7:
                return call("recall", query="unrelated")
            if len(self.requests) == 8:
                return call("shell", command="printf observed")
            return dict(role="assistant", content="Complete")

    probe = Probe()
    with service(root, "host", probe, True, template=None, policy=dict(tools=8)) as (api, _):
        receipt = send(api, "last", "Inspect")
        assert receipt["reply"] == "Complete"
        assert len(probe.requests) == 9
        final = probe.requests[-1]
        assert "observed" in final["messages"][-1]["content"]
        assert not final.get("tools")
        assert len(api("execution/tools", executionId=receipt["runId"])["items"]) == 8


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        callable_prediction(Path(folder))
    with tempfile.TemporaryDirectory() as folder:
        callable_prediction(Path(folder), True)
    with tempfile.TemporaryDirectory() as folder:
        experiment_deadline(Path(folder))
    with tempfile.TemporaryDirectory() as folder:
        late(Path(folder))
    if sys.platform == "linux" and os.getuid():
        with tempfile.TemporaryDirectory() as folder:
            final_command(Path(folder))
        with tempfile.TemporaryDirectory() as folder:
            actions(Path(folder), "host")
        for accepted in (False, True):
            with tempfile.TemporaryDirectory() as folder:
                interruption(Path(folder), accepted)
