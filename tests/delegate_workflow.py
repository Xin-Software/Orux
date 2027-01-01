"""Verify independent workflow receipts through the public service."""
import json
import tempfile
import time
from brain import provider, wait
from grants import client, scope, rejected
from record_queries import records
from pathlib import Path
from workflow_invocation import host, publish, typed_graph, text, ret, row, route, ref, finish, waiting


def notifications(api, thread, count, initial_event=None):
    for _ in range(200):
        messages = [m for m in api("brain/history", conversationId=thread)
                    if m["eventId"] != initial_event]
        if len(messages) >= count and all(m["state"] == "handled" for m in messages):
            assert len(messages) == count, messages
            return [json.loads(m["text"]) for m in messages]
        time.sleep(.05)
    raise AssertionError(messages)


def exercise(state):
    with host(state, True) as api:
        api("brain/setup", identity="Atlas", instructions="Handle requests.", model="default")
        approval = dict(row("ask", "Confirmation", "", [
            route("approve", "Approve", "yes"), route("reject", "Reject", "no"),
            route("operational", "Propagate", "op")]), value=ref("ports.entry.done"))
        child = typed_graph("review", [approval, ret("yes", "ports.entry.done"),
                                       ret("no", "ports.entry.done"), ret("op")])
        version = publish(api, child)["basis"]
        binding = "workflow:review@" + version
        launch = dict(row("launch", "Delegate workflow", "", [route("done", "Accepted", "ret")]),
                      tools=[binding], value=ref("ports.entry.done"))
        helper = typed_graph("parent", [launch, ret("ret", "ports.launch.done")],
                             grants=["workflow/review"])
        helper_binding = "workflow:parent@" + publish(api, helper)["basis"]
        args = dict(workflow="parent", input={"value": "Question"}, idempotencyKey="first")
        parent = api("run/submit", **args)["runId"]
        receipt = json.loads(finish(api, parent)["result"])
        assert receipt["parent"] == parent and receipt["version"] == version
        assert api("run/submit", **args)["runId"] == parent
        run = receipt["runId"]
        question = waiting(api, run)
        assert api("run/get", runId=run)["sessionId"] == receipt["sessionId"]
        for thread in ("a", "b"):
            for _ in range(2):
                api("brain/subscribe", runId=run, conversationId=thread)
            assert api("brain/subscriptions", conversationId=thread)[0]["runId"] == run
            assert notifications(api, thread, 1)[0]["interactionId"] == question["interactionId"]
        api("brain/send", eventId="new", conversationId="other", text="A different question")
        assert wait(api, "other", "new")["reply"]
        response = dict(interactionId=question["interactionId"], expectedRevision=1,
                        response="approve", idempotencyKey="approve")
        token = api("token/create", scopes=[scope("brain/reconcile", run)],
                    expiresAt=int(time.time())+300)
        with client(api, token["token"]) as caller:
            for _ in range(2):
                caller("brain/reconcile", runId=run)
            rejected("forbidden", caller, "brain/reconcile", runId=parent)
            rejected("forbidden", caller, "brain/subscribe", runId=run, conversationId="other")
            rejected("forbidden", caller, "interaction/respond", **response)
        assert waiting(api, run)["interactionId"] == question["interactionId"]

    with host(state, True, configuration={"ORUX_EXECUTION_SLOTS": "2"}) as api:
        api("interaction/respond", **response)
        finish(api, run)
        assert api("run/cancel", runId=run)["state"] == "completed"
        for thread in ("a", "b"):
            api("brain/subscribe", runId=run, conversationId=thread)
            assert notifications(api, thread, 2)[1]["state"] == "completed"

        launch["routes"][0]["to"] = "hold"
        launch["childSessions"] = {binding: {"name": "worker"}}
        publish(api, typed_graph("supervisor", [launch, text("hold", "ret"),
                                                ret("ret", "ports.hold.done")]))
        session = api("session/start", workflow="supervisor")["sessionId"]
        parent = api("run/submit", sessionId=session, input={"value": "Review"},
                     idempotencyKey="second")["runId"]
        waiting(api, parent)
        child, = records(api, parent, "children")
        task = child["child"]
        assert child["root"] == task
        waiting(api, task)
        api("run/cancel", runId=parent)
        finish(api, parent, "cancelled")
        waiting(api, task)
        rejected("child_session_busy", api, "session/close-child", sessionId=session, name="worker")
        api("brain/subscribe", runId=task, conversationId="cancel")
        api("run/cancel", runId=task)
        finish(api, task, "cancelled")
        assert notifications(api, "cancel", 2)[1]["state"] == "cancelled"

        assert api("session/close-child", sessionId=session, name="worker")[0]["closed"]
        uncertain_provider(api)

    def delegate(request):
        last = request["messages"][-1]
        if last["role"] == "tool":
            return dict(role="assistant", content=json.dumps(dict(disposition="handled", reply=last["content"])))
        if json.loads(last["content"]).get("eventId") == "issue":
            from brain import call
            return call("parent", input="Review issue 42")
        return dict(role="assistant", content="Received")

    with provider(state, chat=delegate) as (config, _), host(
            state, True, configuration={**config, "ORUX_EXECUTION_SLOTS": "2"}) as api:
        graph = api("workflow/manage/get", id="orux-brain")["draft"]
        design = graph["design"]
        agent = next(r for r in design["rows"] if r["id"] == "reason")
        agent.update(model="check", tools=[helper_binding],
                     childSessions={helper_binding: {"name": "issue", "delegate": True}})
        revision = publish(api, design, graph["revision"])["basis"]
        api("brain/activate", workflow="orux-brain", version=revision)
        api("brain/send", eventId="issue", conversationId="issue", text="Review issue 42")
        accepted = json.loads(wait(api, "issue", "issue")["reply"])
        assert accepted["status"] == "accepted"
        nested = json.loads(finish(api, accepted["runId"])["result"])
        assert nested["parent"] == accepted["runId"]
        waiting(api, nested["runId"])
        parent_budget = api("execution/metrics", runId=accepted["parent"])["remainingCalls"]
        assert api("execution/metrics", runId=accepted["runId"])["remainingCalls"] == parent_budget
        assert api("execution/metrics", runId=nested["runId"])["remainingCalls"] == parent_budget
        events = notifications(api, "issue", 2, initial_event="issue")
        assert {(e["runId"], e["state"]) for e in events} == {
            (accepted["runId"], "completed"), (nested["runId"], "input")}
        subscriptions = api("brain/subscriptions", conversationId="issue")
        assert {s["runId"] for s in subscriptions} == {accepted["runId"], nested["runId"]}
        api("run/cancel", runId=nested["runId"])
        finish(api, nested["runId"], "cancelled")


def uncertain_provider(api):
    model = dict(row("model", "Managed Inference", "", [route("done", "Done", "ret"),
                 route("operational", "Propagate", "op")]), value=ref("ports.entry.done"))
    child = typed_graph("infer", [model, ret("ret", "ports.model.done"), ret("op")],
                        grants=["model/default", "provider/fixture"])
    binding = "workflow:infer@" + publish(api, child)["basis"]
    launch = dict(row("launch", "Delegate workflow", "", [route("done", "Accepted", "ret")]),
                  tools=[binding], value=ref("ports.entry.done"))
    publish(api, typed_graph("launch-inference", [launch, ret("ret", "ports.launch.done")]))
    parent = api("run/submit", workflow="launch-inference", idempotencyKey="uncertain",
                 input={"value": "fixture.missing_usage"})["runId"]
    task = json.loads(finish(api, parent)["result"])["runId"]
    finish(api, task, "uncertain")
    assert api("run/cancel", runId=task)["state"] == "uncertain"
    assert api("usage/get", runId=task)["unsettled"] == 1
    api("brain/subscribe", runId=task, conversationId="uncertain")
    assert notifications(api, "uncertain", 1)[0]["state"] == "uncertain"


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        exercise(Path(folder))
