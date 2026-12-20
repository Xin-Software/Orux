"""Exercise follow-up scheduling through the AI host and a controlled provider."""
import json
from pathlib import Path
import sqlite3
import tempfile
import time

from brain import provider, wait
from operator_memory import rejected
from workflow_invocation import host, publish, route, row, state_directory


def delivered(api, key):
    for _ in range(200):
        item, = api("brain/promises", id=key)
        if item["state"] == "delivered":
            return item
        time.sleep(.05)
    raise AssertionError(item)


def send(api, key, text, thread="original"):
    api("brain/send", eventId=key, conversationId=thread, text=text)
    return wait(api, thread, key)


def exercise(state, config, requests):
    future = "2099-01-01T00:00:00Z"
    past = "2020-01-01T00:00:00Z"
    proposal = dict(objective="Report verification", criteria="Tests passed",
                    reviewAt=future, eventId="finished",
                    prediction="Tests fail without cache", confidence=95)
    with host(state, True, configuration=config) as api:
        api("brain/setup", template="sequential", identity="Atlas", instructions="Report results.",
            model="check", historyLimit=0)
        api("brain/limits", contexts=1, detailBytes=8192)
        source = send(api, "start", json.dumps(dict(disposition="handled",
                      reply="I will report", promise=proposal)))
        run = source["runId"]
        api("memory/save", runId=run, text=proposal["prediction"], expectedRevision=0)
        send(api, "Finished", "Unrelated", "other")
        assert [c["id"] for c in api("brain/contexts")] == ["other"]
        assert api("brain/promises")[0]["state"] == "open"
        graph = api("workflow/manage/get", id="orux-brain")
        design = graph["draft"]["design"]
        design["title"] = "New reviewer"
        publish(api, design, graph["draft"]["revision"])
        version = api("workflow/manage/get", id="orux-brain")["published"]
        api("brain/activate", workflow="orux-brain", version=version)

    # Simulate transcript expiry while the service is offline. Preserve the receipt.
    with sqlite3.connect(state_directory(state) / "orux.db") as db:
        db.execute("UPDATE brain_inbox SET message='',reply='' WHERE event='start'")
    with host(state, True, configuration=config) as api:
        send(api, "progress", "What remains?")
        progress = json.loads(requests[-1][-1]["content"])
        assert progress["outstanding"]["promises"][0]["id"] == "start"
        result = send(api, "finished", "Tests passed without cache", "other")
        record = delivered(api, "start")
        item = wait(api, "original", record["delivery"])
        assert api("run/get", runId=item["runId"])["workflowVersion"] == version
        assert record["observation"]["runId"] == result["runId"]
        review = json.loads(requests[-1][-1]["content"])
        assert review["source"] == "review" and "history" not in review, review
        assert review["obligation"]["observation"]["message"] == result["text"]
        assert review["replyTo"] == "original"
        evaluated = api("brain/evaluate", id="start", outcome="contradicted")
        assert evaluated["evaluation"] == "contradicted"
        api("memory/save", runId=run, text=result["text"], expectedRevision=1)
        assert api("brain/promises", id="start")[0]["promise"]["confidence"] == 95
        assert api("memory/search")["items"][0]["text"] == result["text"]

        # The deadline and an existing receipt are both eligible at the first poll.
        due = dict(proposal, reviewAt=past)
        del due["eventId"]
        due["runId"] = result["runId"]
        for _ in range(2):
            api("brain/promise", id="Finished", promise=due)
        assert delivered(api, "Finished")["observation"]["state"] == "completed"
        send(api, "late", "Check later")
        api("brain/promise", id="late", promise=dict(proposal, eventId="missing", reviewAt=past))
        assert not delivered(api, "late").get("observation")
        rejected("prediction_unresolved_or_closed", api, "brain/evaluate",
                 id="late", outcome="confirmed")
        send(api, "missing", "Late evidence")
        send(api, "cancel", "Do not send")
        api("brain/promise", id="cancel", promise=dict(proposal, eventId="never"))
        assert api("brain/release", id="cancel")["state"] == "released"
        observed, = api("brain/promises", id="late")
        assert observed["observation"]["message"] == "Late evidence"
        assert not observed.get("evaluation")
        send(api, "early", "Resolve before the deadline")
        api("brain/promise", id="early", promise=dict(proposal, eventId="unused"))
        send(api, "resolve", json.dumps(dict(disposition="handled", reply="Resolved",
                                             resolvePromise="early")))
        assert delivered(api, "early")["delivery"] == "resolve"
        reviews = [json.loads(r[-1]["content"]) for r in requests]
        assert [r["obligation"]["id"] for r in reviews if r["source"] == "review"] == [
            "start", "Finished", "late", "late"]
        assert sum(r["eventId"] == " reconsider late" for r in reviews) == 1


def backlog(state, config, requests):
    # Simulate a recovered backlog. Five messages precede eight overdue reviews.
    with host(state, True, configuration=config) as api:
        api("brain/setup", template="sequential", identity="Atlas", instructions="Report results.",
            model="check", historyLimit=0)
        for i in range(8):
            send(api, f"source{i}", "Request")
        api("brain/disable")
        for i in range(8):
            api("brain/promise", id=f"source{i}", promise=dict(
                objective="Review", criteria="Report", reviewAt="2020-01-01T00:00:00Z"))
    with sqlite3.connect(state_directory(state) / "orux.db") as db:
        db.executemany("""
            INSERT INTO brain_inbox(event,thread,message,remember,created)
            VALUES(?, 'original','Message',0,CURRENT_TIMESTAMP)
        """, [(f"normal{i}",) for i in range(5)])
    requests.clear()
    with host(state, True, configuration=config) as api:
        api("brain/restore", target="default")
        for i in range(8):
            delivered(api, f"source{i}")
        wait(api, "original", "normal4")
        order = [json.loads(r[-1]["content"]) for r in requests]
        assert [r["eventId"] for r in order if r["source"] == "operator"] == [
            f"normal{i}" for i in range(5)]
        assert [r["source"] for r in order] == (
            ["operator"] * 4 + ["review"] * 3 + ["operator"] + ["review"] * 5)


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder, provider(Path(folder)) as controlled:
        exercise(Path(folder), *controlled)
    with tempfile.TemporaryDirectory() as folder, provider(Path(folder)) as controlled:
        backlog(Path(folder), *controlled)


def retry_review(state):
    attempts = []

    def respond(turn):
        if turn["source"] == "review":
            attempts.append(turn["eventId"])
            if len(attempts) == 1:
                return '{"disposition":"deferred"}'
        return "Recorded"

    with provider(state, respond=respond) as (config, _), host(state, True, configuration=config) as api:
        api("brain/setup", template="sequential", identity="Atlas", instructions="Report", model="check")
        send(api, "recover", "Check deployment")
        api("brain/promise", id="recover", promise=dict(
            objective="Review", criteria="Deployment finished", reviewAt="2020-01-01T00:00:00Z"))
        review = delivered(api, "recover")
        assert attempts == [review["delivery"]] * 2
        assert len(api("brain/history", conversationId="original")) == 2


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        retry_review(Path(folder))


def independent(state):
    future = "2099-01-01T00:00:00Z"
    task = dict(objective="Verify release", criteria="All tests pass", reviewAt=future)
    obligations = [
        dict(task, id="tests", kind="expectation", prediction="Tests fail", confidence=90,
             eventId="test-result"),
        dict(task, id="compat", kind="expectation", prediction="No ABI change", confidence=70,
             eventId="abi-result"),
        dict(task, id="report", kind="intention", eventId="test-result"),
        dict(task, id="review", kind="intention", eventId="approval"),
    ]

    del obligations[0]["reviewAt"]

    def respond(turn):
        if turn.get("stage") == "attention":
            return "{}"
        if turn["source"] == "consolidation":
            return json.dumps(dict(belief="Tests can pass", opposed=[]))
        if turn.get("stage") == "reflection":
            page = turn["context"]
            definition = dict(name="lesson", version=1, schema=dict(type="object",
                properties={"text": dict(type="string")}, required=["text"]))
            lesson = dict(name="lesson", version=1, definition=definition,
                          payload=dict(text="Builds can pass without prefetch"))
            return json.dumps(dict(contextId=page["id"], expectedRevision=page["revision"],
                events=[t["eventId"] for t in page["turns"]], level="reduced",
                summary="Unexpected success", learning=[lesson]))
        if turn["eventId"] == "build":
            return json.dumps(dict(disposition="handled", reply="Running", obligations=obligations))
        if turn["source"] == "review" and turn["obligation"]["id"] == "tests":
            assert turn["obligation"]["observation"]["message"] == "All tests passed"
            return json.dumps(dict(explanation="Unexpected success", evaluation="contradicted",
                                   reflect=turn["origin"]["contextId"]))
        if turn["message"] == "prefetch":
            return turn["documents"][0]["evidence"]["text"]
        return "Reported"

    with provider(state, respond=respond) as (config, requests):
        with host(state, True, configuration=config) as api:
            api("brain/setup", template="sequential", identity="Atlas", instructions="Report results.", model="check")
            source = send(api, "build", "Check release")
            assert api("brain/release", id="review")["state"] == "released"
        with host(state, True, configuration=config) as api:
            count = len(requests)
            pending, = api("brain/promises", id="tests")
            assert "reviewAt" not in pending["promise"]
            rejected("invalid_promise_trigger", api, "brain/promise", id="empty",
                     sourceEventId="build", promise=dict(objective="Verify", criteria="OK"))
            time.sleep(.5)
            assert len(requests) == count
            for _ in range(2):
                send(api, "test-result", "All tests passed", "ci")
            assert delivered(api, "report")["sourceRunId"] == source["runId"]
            for _ in range(200):
                records = {item["id"]: item for item in api("brain/promises")}
                if records["tests"].get("evaluation"):
                    break
                time.sleep(.05)
            assert records["tests"]["evaluation"] == "contradicted", records
            assert records["tests"]["promise"]["prediction"] == "Tests fail"
            assert records["tests"]["state"] == "reviewed" and not records["tests"].get("delivery")
            assert records["review"]["state"] == "released" and records["compat"]["state"] == "open"
            assert {r["sourceEventId"] for r in records.values()} == {"build"}
            assert send(api, "lesson", "prefetch", "another")["reply"] == (
                "Builds can pass without prefetch")
            proposal = dict(task, kind="intention", eventId="release")
            for _ in range(2):
                api("brain/promise", id="ship", sourceEventId="build", promise=proposal)
            rejected("idempotency_conflict", api, "brain/promise",
                     id="ship", sourceEventId="test-result", promise=proposal)
            rejected("invalid_kind", api, "brain/promise", id="missing-prediction",
                     sourceEventId="build", promise=dict(proposal, kind="expectation"))
            api("brain/consolidate", topic="tests", events=["build", "test-result"])
            for _ in range(200):
                history = [json.loads(r[-1]["content"]) for r in requests]
                if any(turn["source"] == "consolidation" for turn in history):
                    break
                time.sleep(.05)
            experiences = next(t["experiences"] for t in history if t["source"] == "consolidation")
            reviews = [t for t in history if t.get("obligation") and t["obligation"]["id"] == "tests"]
            assert len(reviews) == 1
            assert len(experiences) == 2
            expected = {e["id"]: e for e in experiences[0]["expectations"]}
            assert expected["tests"]["evaluation"] == "contradicted"
            assert expected["compat"].get("evaluation") is None
            rejected("prediction_unresolved_or_closed", api, "brain/evaluate",
                     id="tests", outcome="confirmed")
            rejected("prediction_unresolved_or_closed", api, "brain/evaluate",
                     id="report", outcome="confirmed")


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        independent(Path(folder))


def before_action(state):
    from threading import Event

    started, resume = Event(), Event()
    with provider(state, (started, resume)) as (config, _), host(
            state, True, configuration=config) as api:
        api("brain/setup", template="sequential", identity="Atlas", instructions="Verify", model="check")
        draft = api("workflow/manage/get", id="orux-brain")["draft"]
        design = draft["design"]
        prediction = dict(id="estimate", kind="expectation", prediction="Tests will pass",
                          confidence=90, objective="Check release", criteria="Verify exit code",
                          eventId="complete", reviewAt="2099-01-01T00:00:00Z")
        entry = next(r for r in design["rows"] if r["id"] == design["start"])
        edge, = entry["routes"]
        record = row("predict", "Agent records", "", [route("done", "Done", edge["to"])])
        record.update(configuration=dict(method="obligations"),
                      value=dict(kind="literal", value=json.dumps([prediction])))
        edge["to"] = "predict"
        design["rows"].insert(1, record)
        publish(api, design, draft["revision"])
        version = api("workflow/manage/get", id="orux-brain")["published"]
        api("brain/activate", workflow="orux-brain", version=version)
        api("brain/send", eventId="predict", conversationId="ci", text="hold admission")
        try:
            assert started.wait(10)
            estimate, = api("brain/promises", id="estimate")
            assert estimate["promise"]["prediction"] == "Tests will pass"
            assert estimate["sourceEventId"] == "predict" and not estimate.get("observation")
            assert api("brain/history", conversationId="ci")[0]["state"] == "running"
        finally:
            resume.set()
        wait(api, "ci", "predict")


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        before_action(Path(folder))


def delayed_subject(state, retire, previous=None):
    from workflow_invocation import typed_graph, ret, ref, waiting, finish

    garden = json.dumps(dict(contextId="garden", objective="Water the seedlings"))

    def respond(turn):
        if turn.get("stage") == "attention":
            return garden if turn["eventId"] == "water" else "{}"
        return "Recorded"

    with provider(state, respond=respond) as (config, requests):
        with host(state, True, configuration=config, binary=previous) as api:
            api("brain/setup", template="sequential", identity="Atlas", instructions="Review", model="check")
            ask = dict(row("ask", "Confirmation", "", [
                route("approve", "Approve", "yes"), route("reject", "Reject", "no"),
                route("operational", "Propagate", "op")]), value=ref("ports.entry.done"))
            child = typed_graph("watering", [ask, ret("yes", "ports.entry.done"),
                                            ret("no", "ports.entry.done"), ret("op")])
            binding = "workflow:watering@" + publish(api, child)["basis"]
            draft = api("workflow/manage/get", id="orux-brain")["draft"]
            design = draft["design"]
            recall = next(r for r in design["rows"] if r["id"] == "recall")
            target = recall["routes"][0]["to"]
            recall["routes"][0]["to"] = "check"
            design["rows"].extend([
                dict(row("check", "Condition", "", [route("true", "True", "launch"),
                     route("false", "False", "continue")]), op="equals",
                     value=ref("vars.selection"), right=dict(kind="literal", value=garden)),
                dict(row("launch", "Delegate workflow", "", [route("done", "Done", "continue")]),
                     tools=[binding], value=ref("ports.entry.done")),
                row("continue", "Merge", "", [route("done", "Done", target)]),
            ])
            version = publish(api, design, draft["revision"])["basis"]
            api("brain/activate", workflow="orux-brain", version=version)
            send(api, "release", "Private release detail")
            source = send(api, "water", "Use the green can")
            delegated, = api("brain/subscriptions", conversationId="original")
            run = delegated["runId"]
            question = waiting(api, run)
            task = dict(objective="Report watering", criteria="Watered")
            if retire:
                if previous:
                    task["reviewAt"] = "2099-01-01T00:00:00Z"
                api("brain/promise", id="watering", sourceEventId="water",
                    promise=dict(task, runId=run))
            for _ in range(200):
                if len(api("brain/history", conversationId="original")) == 3:
                    break
                time.sleep(.05)
            item = api("brain/history", conversationId="original")[-1]
            wait(api, "original", item["eventId"])
            api("brain/focus", conversationId="original", contextId="release", objective="Release")
            send(api, "continue", "More release work")
            if retire:
                for _ in range(3):
                    context = next(c for c in api("brain/contexts") if c["id"] == "garden")
                    api("brain/compact", contextId="garden", expectedRevision=context["revision"])
                send(api, "reuse", "Unrelated replacement", "garden")
            api("brain/disable")
            if not retire:
                api("brain/promise", id="watering", sourceEventId="water",
                    promise=dict(task, reviewAt="2020-01-01T00:00:00Z"))
        with host(state, True, configuration=config) as api:
            api("brain/restore", target="default")
            assert send(api, "water", "Use the green can")["runId"] == source["runId"]
            api("interaction/respond", interactionId=question["interactionId"],
                expectedRevision=1, response="approve", idempotencyKey="approve")
            finish(api, run)
            delivered(api, "watering")
            for _ in range(2):
                api("brain/subscribe", runId=run, conversationId="original")
            for _ in range(200):
                history = api("brain/history", conversationId="original")
                if len(history) == 6 and all(item["state"] == "handled" for item in history):
                    break
                time.sleep(.05)
            assert len(history) == 6 and all(item["state"] == "handled" for item in history), history
            turns = [json.loads(r[-1]["content"]) for r in requests]
            delayed = [t for t in turns if t["source"] in ("internal", "review")]
            assert len(delayed) == 3, delayed
            for index, turn in enumerate(delayed):
                # A previous binary handled the input request before the upgrade.
                if previous and not index:
                    continue
                if turn["source"] == "internal":
                    status = turn["currentWork"]
                    assert status["runId"] == run
                    assert status["pending"] == (index == 0)
                    if index:
                        assert status["state"] == "completed"
                assert turn["replyTo"] == "original"
                assert "release" not in str(turn["history"]).lower(), turn
                assert turn["origin"]["eventId"] == "water"
                assert turn["origin"]["runId"] == source["runId"]
                assert turn["origin"]["objective"] == "Water the seedlings"
                if retire and index:
                    assert turn["origin"]["archived"] and not turn["history"]
                else:
                    assert "Use the green can" in str(turn["history"])


if __name__ == "__main__":
    for retired in (False, True):
        with tempfile.TemporaryDirectory() as folder:
            delayed_subject(Path(folder), retired)


def without_context(state):
    from workflow_invocation import typed_graph, ret

    with provider(state) as (config, requests), host(state, True, configuration=config) as api:
        api("brain/setup", template="sequential", identity="Atlas", instructions="Report", model="check")
        send(api, "before", "Unrelated evidence")
        reply = dict(row("answer", "Format text", "", [route("done", "Done", "end")]),
                     value=dict(kind="template", value="Received {{ports.entry.done}}"))
        draft = publish(api, typed_graph("plain", [reply, ret("end", "ports.answer.done")]))
        api("brain/activate", workflow="plain", version=draft["basis"])
        source = send(api, "stateless", "Check progress")
        api("brain/restore", target="default")
        task = dict(objective="Report progress", criteria="Did the run finish?", runId=source["runId"])
        api("brain/promise", id="stateless", promise=task)
        assert delivered(api, "stateless")["observation"]["state"] == "completed"
        review = json.loads(requests[-1][-1]["content"])
        assert review["origin"]["eventId"] == "stateless"
        assert not review["history"] and "Unrelated evidence" not in str(review)
        assert [c["visits"] for c in api("brain/contexts")] == [1]


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        without_context(Path(folder))


# Optional upgrade check. Supply a baseline AI executable from a separate build.
if __name__ == "__main__":
    import os

    if previous := os.environ.get("ORUX_PREVIOUS_AI"):
        for retired in (False, True):
            with tempfile.TemporaryDirectory() as folder:
                delayed_subject(Path(folder), retired, Path(previous).resolve())
