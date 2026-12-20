"""Exercise follow-up scheduling through the AI host and a controlled provider."""
import json
from pathlib import Path
import sqlite3
import tempfile
import time

from brain import provider, wait
from operator_memory import rejected
from workflow_invocation import host, publish, state_directory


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
        api("brain/setup", identity="Atlas", instructions="Report results.",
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
        assert review["source"] == "review" and not (review["history"] or {}).get("turns"), review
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
            "start", "Finished", "late"]


def backlog(state, config, requests):
    # Simulate a recovered backlog. Five messages precede eight overdue reviews.
    with host(state, True, configuration=config) as api:
        api("brain/setup", identity="Atlas", instructions="Report results.",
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
        delivered(api, "source7")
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
        api("brain/setup", identity="Atlas", instructions="Report", model="check")
        send(api, "recover", "Check deployment")
        api("brain/promise", id="recover", promise=dict(
            objective="Review", criteria="Deployment finished", reviewAt="2020-01-01T00:00:00Z"))
        review = delivered(api, "recover")
        assert attempts == [review["delivery"]] * 2
        assert len(api("brain/history", conversationId="original")) == 2


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        retry_review(Path(folder))
