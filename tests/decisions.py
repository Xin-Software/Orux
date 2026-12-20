"""Check decision contracts through the real brain workflow and model requests."""
import json
from pathlib import Path
import tempfile
import time

from brain import provider, wait
from workflow_invocation import host


def prediction(state, outputs, expected, reflect=False, timer=False):
    attempts = []

    def respond(turn):
        if turn["source"] == "review":
            attempts.append(turn)
            return outputs[min(len(attempts), len(outputs)) - 1]
        if turn.get("stage") == "reflection":
            return "malformed reflection"
        if turn.get("stage") == "attention":
            return "{}"
        return "Plain reply"

    with provider(state, respond=respond) as (config, messages), host(state, True, configuration=config) as api:
        api("brain/setup", template="sequential", identity="Atlas", instructions="Review tests.", model="check")
        api("brain/send", eventId="start", conversationId="work", text="Test without cache.")
        assert wait(api, "work", "start")["reply"] == "Plain reply"
        trigger = dict(reviewAt="2020-01-01T00:00:00Z") if timer else dict(eventId="result")
        api("brain/promise", id="start", promise=dict(kind="expectation", objective="Check build",
            criteria="All tests pass", prediction="Tests fail without cache", confidence=95, **trigger))
        if not timer:
            api("brain/send", eventId="result", conversationId="work", text="Tests passed")
            wait(api, "work", "result")
        for _ in range(240):
            record, = api("brain/promises", id="start")
            if record["reviewState"] in ("handled", "failed"):
                break
            time.sleep(.05)
        assert record["reviewState"] == ("failed" if expected == "invalid" else "handled"), record
        assert len(attempts) == len(outputs), attempts
        review = wait(api, "work", attempts[0]["eventId"], record["reviewState"])
        assert review["runId"] == record["reviewRunId"]
        if expected == "invalid":
            assert review["reason"] == "invalid_prediction_output" and not review["reply"]
        else:
            assert review["reply"] == ("The outcome remains open." if expected == "unknown"
                                       else "All tests passed without a cache.")
        assert not record.get("delivery")
        assert record["state"] == ("queued" if expected == "invalid" else "reviewed")
        assert record.get("evaluation") == (expected if expected in ("confirmed", "contradicted") else None)
        assert timer or record["observation"]["message"] == "Tests passed"
        assert all(t.get("stage") == "prediction" and "memories" not in t for t in attempts)
        if reflect:
            reflection = json.loads(messages[-1][-1]["content"])
            assert reflection["stage"] == "reflection"
            assert reflection["review"]["observation"]["message"] == "Tests passed"
            assert reflection["evaluation"] == "contradicted"


def attention(state, outputs, valid):
    attempts = []

    def respond(turn):
        if turn.get("stage") == "attention":
            attempts.append(turn)
            return outputs[min(len(attempts), len(outputs)) - 1]
        return "Answer"

    with provider(state, respond=respond) as (config, requests), host(state, True, configuration=config) as api:
        api("brain/setup", template="sequential", identity="Atlas", instructions="Route.", model="check")
        api("brain/send", eventId="first", conversationId="a", text="Start")
        wait(api, "a", "first")
        api("brain/send", eventId="next", conversationId="a", text="Continue")
        item = wait(api, "a", "next", "handled" if valid else "failed")
        if not valid:
            assert item["reason"] == "invalid_attention_output" and not item["reply"]
        assert len(attempts) == len(outputs)
        assert len(requests) == 1 + len(outputs) + int(valid)


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        prediction(Path(folder), ["Not sure", '{"evaluation":"maybe"}'], "invalid")
    with tempfile.TemporaryDirectory() as folder:
        attention(Path(folder), ["answer", '{"wrong":true}'], False)

    surprise = dict(evaluation="contradicted", explanation="All tests passed without a cache.")
    unknown = json.dumps(dict(evaluation="unknown", explanation="The outcome remains open."))
    for outputs, expected, reflect, timer in [
        (["```json\n" + json.dumps(surprise) + "\n```"], "contradicted", False, False),
        (["{bad", json.dumps(dict(surprise, reflect="work"))], "contradicted", True, False),
        (['{"evaluation":"confirmed"}', unknown], "unknown", False, False),
        ([json.dumps(surprise), unknown], "unknown", False, True),
        ([json.dumps(dict(surprise, evaluation="maybe")), "{}"], "invalid", False, False),
    ]:
        with tempfile.TemporaryDirectory() as folder:
            prediction(Path(folder), outputs, expected, reflect, timer)
    for outputs in [
        [json.dumps(dict(contextId="x", query=" ")), "{}"],
        ["{}"],
        ['```json\n{"contextId":"a"}\n```'],
        ['{"contextId":2}', '{}'],
    ]:
        with tempfile.TemporaryDirectory() as folder:
            attention(Path(folder), outputs, True)
