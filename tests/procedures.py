"""Check that only a designated brain revision can improve approved procedures."""
import json
import tempfile
import time
from pathlib import Path
from threading import Event

from brain import provider, wait
from record_queries import records
from grants import client, scope
from operator_memory import rejected
from workflow_invocation import caller, finish, host, publish, ret, route, row, typed_graph


def exercise(state):
    seen = []
    started, resume = Event(), Event()

    def respond(turn):
        if turn.get("stage") == "attention":
            return "{}"
        choices = turn.get("procedures") or []
        seen.append(choices)
        if not choices:
            return "No procedure to change."
        if turn["message"] == "Check again":
            started.set()
            assert resume.wait(20)
        request, = choices
        design = typed_graph("report", [
            dict(row("prefix", "Format text", "", [route("done", "Done", "result")]),
                 value=dict(kind="template", value="Verified: {{ports.entry.done}}")),
            ret("result", "ports.prefix.done")])
        if turn["message"] == "Check again":
            design["title"] = "Change after revocation"
        request.update(rationale="Mark verified results", evidence=turn["eventId"], design=design)
        request["tests"] = [dict(input="passed", expected="Verified: passed")]
        if turn["message"] == "Invalid prediction":
            return json.dumps(dict(disposition="handled", reply="Updated", procedure=request,
                                   obligations=[dict(id="existing", kind="expectation",
                                       objective="Verify", criteria="Pass", prediction="Pass",
                                       confidence=90, reviewAt="2099-01-01T00:00:00Z")]))
        return json.dumps(dict(disposition="handled", reply="Updated", procedure=request))

    with provider(state, respond=respond) as (configuration, messages), host(
            state, True, configuration=configuration) as api:
        initial = publish(api, typed_graph("report", [ret("result", "ports.entry.done")]))
        status = api("brain/setup", identity="Atlas", instructions="Review", model="check")
        version = status["version"]
        grant = api("token/create", expiresAt=int(time.time()) + 300,
                    scopes=[scope("workflow/manage/revise", "report"),
                            scope("workflow/manage/revise", "orux-brain")])
        binding = dict(version=version, grantId=grant["grant"]["id"])
        with client(api, grant["token"]) as scoped:
            rejected("forbidden", scoped, "brain/authority", **binding)

        def send(event, text):
            api("brain/send", conversationId="mail", eventId=event, text=text)

        def report(key):
            run = api("run/submit", workflow="report", input={"value": "passed"},
                      idempotencyKey=key)
            return finish(api, run["runId"])["result"]

        send("first", "Review")
        wait(api, "mail", "first")
        assert not seen[-1] and report("before") == "passed"
        rejected("brain_changed", api, "brain/authority", version=initial["basis"],
                 grantId=binding["grantId"])
        api("brain/authority", **binding)
        graph = api("workflow/manage/get", id="orux-brain")["draft"]
        alternate = publish(api, dict(graph["design"], title="Alternative"), graph["revision"])
        api("brain/activate", workflow="orux-brain", version=alternate["basis"])
        send("alternative", "Review")
        wait(api, "mail", "alternative")
        assert not seen[-1] and report("alternative") == "passed"
        api("brain/restore", target="default")
        api("brain/promise", id="existing", sourceEventId="first", promise=dict(
            objective="Original", criteria="Check", reviewAt="2099-01-01T00:00:00Z"))
        send("invalid", "Invalid prediction")
        wait(api, "mail", "invalid", "failed")
        assert report("unchanged") == "passed"
        send("revise", "Clarify the reports")
        wait(api, "mail", "revise")
        assert report("after") == "Verified: passed"
        published = api("workflow/manage/get", id="report")["published"]
        change = api("workflow/manage/compare", id="report", version=published)
        assert change["author"] == binding["grantId"] and change["previous"] == initial["basis"]
        assert binding["grantId"] not in str(messages) and grant["token"] not in str(messages)
        send("race", "Check again")
        try:
            assert started.wait(12)
            api("token/revoke", id=binding["grantId"])
        finally:
            resume.set()
        wait(api, "mail", "race", "failed")
        assert api("workflow/manage/get", id="report")["published"] == published
        send("revoked", "Review")
        wait(api, "mail", "revoked")
        assert not seen[-1]


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as directory:
        exercise(Path(directory))


def creation(state):
    """Run a proposed graph on examples before allowing it into the catalogue."""
    def respond(turn):
        if turn.get("stage") == "attention":
            return "{}"
        if turn["message"] == "Format the third report":
            return "Three"
        if not turn["procedures"]:
            return "No authority."
        request, = turn["procedures"]
        key = request["id"]
        prefix = "Report" if request.get("create") else "Replacement"
        request.update(rationale="Reuse the repeated heading", evidence="Two requests",
            design=typed_graph(key, [
                dict(row("prefix", "Format text", "", [route("done", "Done", "result")]),
                     value=dict(kind="template", value=prefix + ": {{ports.entry.done}}")),
                ret("result", "ports.prefix.done")]),
            tests=[dict(input="One", expected=prefix + ": One"),
                   dict(input="Two", expected="Report: Two")])
        if turn["message"] == "Race publication":
            request["tests"] = [dict(input=str(i), expected="Replacement: " + str(i))
                                for i in range(4)]
        return json.dumps(dict(disposition="handled", reply="Published", procedure=request))

    with provider(state, respond=respond) as (configuration, _), host(
            state, True, configuration=configuration) as api:
        version = api("brain/setup", identity="Atlas", instructions="Review", model="check")["version"]
        grant = api("token/create", expiresAt=int(time.time()) + 300,
                    scopes=[scope("workflow/manage/create", "heading"),
                            scope("workflow/manage/revise", "heading")])
        api("brain/authority", version=version, grantId=grant["grant"]["id"])
        api("brain/send", conversationId="mail", eventId="create", text="Automate repeated headings")
        result = wait(api, "mail", "create")
        current = api("workflow/manage/get", id="heading")
        assert current["draft"]["basis"] == current["published"]
        comparison = api("workflow/manage/compare", id="heading", version=current["published"])
        assert comparison["before"] is None and comparison["previous"] is None
        tests = json.loads(comparison["evidence"])["tests"]
        assert len(set(tests)) == 2
        outcomes = [api("run/get", runId=run) for run in tests]
        assert sorted(case["result"] for case in outcomes) == ["Report: One", "Report: Two"]
        assert all(case["workflowVersion"] == current["published"] for case in outcomes)
        assert result["reply"] == "Published"
        api("brain/send", conversationId="mail", eventId="bad", text="Try a replacement")
        wait(api, "mail", "bad", "failed")
        assert current["draft"] == api("workflow/manage/get", id="heading")["draft"]
        api("brain/send", eventId="revoke", conversationId="mail", text="Race publication")
        deadline = time.monotonic() + 15
        while time.monotonic() < deadline:
            parent = api("brain/history", conversationId="mail")[-1]
            if parent.get("runId") and records(api, parent["runId"], "children"):
                break
            time.sleep(.01)
        else:
            raise AssertionError(parent)
        api("token/revoke", id=grant["grant"]["id"])
        # Revocation can stop an admitted child or reject the final publication.
        for _ in range(300):
            receipt = api("brain/history", conversationId="mail")[-1]
            if receipt["state"] not in ("running", "queued"):
                break
            time.sleep(.05)
        assert receipt["state"] in ("failed", "uncertain"), receipt
        if receipt["state"] == "uncertain":
            assert not api("brain/status")["enabled"]
        assert current["draft"] == api("workflow/manage/get", id="heading")["draft"]
        # Use the standard callable from a later coordinator revision.
        draft = api("workflow/manage/get", id="orux-brain")["draft"]
        design = draft["design"]
        binding = "workflow:heading@" + current["published"]
        call, returns = caller(api, "use", "Call workflow", binding)
        call["value"] = dict(kind="reference", source="ports.learn.done")
        rows = design["rows"]
        rows.remove(next(r for r in rows if r["id"] == "reply"))
        next(r for r in rows if r["id"] == "settled")["routes"][0]["to"] = "use"
        rows.extend([call, *returns])
        edited = publish(api, design, draft["revision"])
        api("brain/activate", workflow="orux-brain", version=edited["basis"])
        api("brain/send", eventId="later", conversationId="mail", text="Format the third report")
        assert wait(api, "mail", "later")["reply"] == "Report: Three"


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as directory:
        creation(Path(directory))
