"""Verify scoped management through live sockets and HTTP across a restart."""

from contextlib import contextmanager
import json
from pathlib import Path
import sqlite3
import tempfile
import time
import urllib.error
import urllib.request

import websocket

from brain import provider_checks, wait
from operator_memory import rejected
from workflow_invocation import host, finish, publish, request, ret, state_directory, typed_graph


@contextmanager
def client(api, token):
    ws = websocket.create_connection(
        api.base.replace("http:", "ws:") + "/v1/ws", suppress_origin=True,
        header=["Authorization: Bearer " + token],
    )
    try:
        assert "workflows" not in request(ws, "initialize", {})
        yield lambda method, **params: request(ws, method, params)
    finally:
        ws.close()


def http(api, token, path, status, data=None):
    req = urllib.request.Request(api.base + "/v1/" + path,
        headers={"Authorization": "Bearer " + token, "Content-Type": "application/json"},
        data=json.dumps(data).encode() if data is not None else None)
    try:
        with urllib.request.urlopen(req) as response:
            assert response.status == status
            return json.load(response)
    except urllib.error.HTTPError as error:
        assert error.code == status, error.code


def scope(operation, resource):
    return dict(operation=operation, resource=resource)


def exercise(state):
    expiry = int(time.time()) + 300
    with host(state, True) as api:
        status = api("brain/setup", identity="Atlas", instructions="Review incidents.", model="default")
        message = dict(eventId="same", conversationId="thread", text="Incident report")
        api("brain/send", **message, remember=True)
        operator = wait(api, "thread", "same")
        run = operator["runId"]
        exact = api("token/create", expiresAt=expiry, scopes=[
            scope("memory/search", run), scope("brain/subscriptions", "thread"),
            scope("environment/get", "absent")])
        with client(api, exact["token"]) as agent:
            assert agent("memory/search", runId=run)["items"][0]["text"] == message["text"]
            rejected("forbidden", agent, "memory/search")
            rejected("forbidden", agent, "memory/search", runId="other")
            assert agent("brain/subscriptions", conversationId="thread") == []
            rejected("forbidden", agent, "brain/subscriptions", conversationId="other")
            rejected("unknown_environment", agent, "environment/get", environmentId="absent")
            rejected("forbidden", agent, "environment/get", environmentId="other")
        read = scope("run/get", run)
        binding = dict(workflowVersion=status["version"], environmentId="dev")
        rejected("invalid_command_grant", api, "token/create", command=binding,
                 scopes=[scope("run/cancel", run)], expiresAt=expiry)
        parent = api("token/create", scopes=[read], canIssue=True, expiresAt=expiry)
        with client(api, parent["token"]) as caller:
            assert caller("token/current")["canIssue"]
            rejected("forbidden", caller, "token/create", command=binding,
                     scopes=[read], expiresAt=expiry)
            rejected("forbidden", caller, "token/create", scopes=[read], expiresAt=expiry+1)
            rejected("forbidden", caller, "token/create",
                     scopes=[scope("run/cancel", run)], expiresAt=expiry)
            child = caller("token/create", scopes=[read], expiresAt=expiry-1)
        token = child["token"]
        assert token not in str(api("token/list"))
        assert parent["token"] not in str(api("token/list"))
        with client(api, token) as scoped:
            assert scoped("run/get", runId=run)["runId"] == run
            assert http(api, token, "runs/" + run, 200)["runId"] == run
            http(api, token, "runs/other", 403)
            http(api, token, "runs/" + run + "/cancel", 403, {})
            http(api, token, "resources", 403)
            for method in ("run/cancel", "memory/search", "execution/subscribe",
                           "session/start", "interaction/respond", "workflow/manage/publish"):
                rejected("forbidden", scoped, method, runId=run)
            rejected("unknown_grant", scoped, "token/revoke", id=parent["grant"]["id"])
            rejected("forbidden", scoped, "token/create", scopes=[read], expiresAt=expiry-2)

    with host(state, True) as api, client(api, token) as scoped:
        assert scoped("run/get", runId=run)["runId"] == run
        api("token/revoke", id=parent["grant"]["id"])
        rejected("unauthorized", scoped, "run/get", runId=run)
        http(api, token, "runs/" + run, 401)
        assert api("token/inspect", id=child["grant"]["id"])["revoked"]
        send = scope("brain/send", "thread")
        history = scope("brain/history", "thread")
        grant = api("token/create", scopes=[send, history], expiresAt=expiry, maxInputs=1,
                    brainVersion=status["version"])
        with client(api, grant["token"]) as agent:
            assert agent("brain/history", conversationId="thread") == []
            rejected("forbidden", agent, "brain/history", conversationId="other")
            rejected("forbidden", agent, "brain/send", **message, remember=True)
            agent("brain/send", **message)
            assert not wait(agent, "thread", "same")["sources"]
            agent("brain/send", **message)
            rejected("grant_exhausted", agent, "brain/send", **dict(message, eventId="more"))
        assert len(api("brain/history", conversationId="thread")) == 1
        publish(api, typed_graph("pure", [ret("reply", "ports.entry.done")]))
        version = api("workflow/manage/get", id="pure")["published"]
        limits = dict(scopes=[scope("run/submit", version),
            scope("run/submit", status["version"])], maxInputs=1, expiresAt=expiry)
        submitter = api("token/create", canIssue=True, **limits)
        with client(api, submitter["token"]) as call:
            submission = dict(workflow="pure", workflowVersion=version,
                              input={"value": "hello"}, idempotencyKey="one")
            rejected("forbidden", call, "run/submit", **dict(submission, sessionId="other"))
            rejected("forbidden", call, "run/submit", **dict(submission,
                workflow="orux-brain", workflowVersion=status["version"]))
            delegated = call("token/create", **limits)
            http_run = http(api, delegated["token"], "runs", 202, submission)
            finish(api, http_run["runId"])
            rejected("grant_exhausted", call, "run/submit", **submission)
            with client(api, delegated["token"]) as restricted:
                assert restricted("run/submit", **submission)["runId"] == http_run["runId"]
        temporary = api("token/create", expiresAt=int(time.time()) + 2, scopes=[read])
        with client(api, temporary["token"]) as soon:
            time.sleep(2.1)
            rejected("unauthorized", soon, "token/current")

    with sqlite3.connect(state_directory(state) / "orux.db") as db:
        audit = db.execute("select * from grant_audit").fetchall()
        assert any(row[1] == submitter["grant"]["id"] and row[2] == "denied:run/submit" for row in audit)
        assert {"token/create", "token/revoke", "run/get"} <= {row[2] for row in audit}
        assert all(t not in str(audit) for t in [token, api.token, parent["token"]])


def revoke_waiting(api, started, resume):
    status = api("brain/status")
    rules = dict(expiresAt=int(time.time()) + 300, maxInputs=1,
        brainVersion=status["version"], scopes=[scope("brain/send", "external")])
    parent = api("token/create", canIssue=True, **rules)
    with client(api, parent["token"]) as issuer:
        child = issuer("token/create", **rules)
    api("brain/send", eventId="slow", conversationId="local", text="hold admission")
    assert started.wait(15)
    with client(api, child["token"]) as sender:
        result = sender("brain/send", eventId="queued", conversationId="external", text="revoked")
        assert result["state"] == "queued"
        api("token/revoke", id=parent["grant"]["id"])
        rejected("unauthorized", sender, "token/current")
    resume.set()
    api("brain/send", eventId="after", conversationId="local", text="after revoke")
    wait(api, "local", "after")
    failed, = api("brain/history", conversationId="external", grantId=child["grant"]["id"])
    assert failed["state"] == "failed" and failed["reason"] == "unauthorized", failed
    assert not failed["runId"]
    assert api("brain/status")["enabled"]


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        exercise(Path(folder))
    with tempfile.TemporaryDirectory() as folder:
        provider_checks(Path(folder), revoke_waiting)


def custom_brains(state):
    from brain import provider
    from threading import Event
    from workflow_invocation import caller, row, route

    started, resume = Event(), Event()

    def echo(turn):
        text = turn["message"]
        # Integration requests still carry the grant-scoped envelope.
        return json.loads(text)["message"] if text.startswith("{") else text

    with provider(state, (started, resume), respond=echo) as (config, requests), host(
            state, True, configuration=config) as api:
        api("brain/setup", identity="Atlas", instructions="Review.", model="check")

        def activate(title):
            draft = api("workflow/manage/get", id="orux-brain")["draft"]
            design = dict(draft["design"], title=title)
            # Custom integrations cannot bind local memory or task tools.
            for step in design["rows"]:
                step.pop("tools", None)
            version = publish(api, design, draft["revision"])["basis"]
            api("brain/activate", workflow="orux-brain", version=version)
            return version

        rules = dict(expiresAt=int(time.time()) + 300, maxInputs=3,
                     scopes=[scope("brain/send", "thread"), scope("brain/history", "thread")])
        first = activate("Review messages")
        rejected("forbidden", api, "token/create", brainVersion=first, **rules)
        parent = api("token/create", brainVersion=first, approveCustomBrain=True,
                     canIssue=True, **rules)
        with client(api, parent["token"]) as issuer:
            rejected("forbidden", issuer, "token/create", brainVersion=first,
                     approveCustomBrain=True, **rules)
            grant = issuer("token/create", brainVersion=first, **rules)
        message = dict(eventId="one", conversationId="thread", text="build completed")
        with client(api, grant["token"]) as sender:
            rejected("forbidden", sender, "brain/send", **dict(message, conversationId="other"))
            api("brain/send", **dict(message, text="private build"), remember=True)
            wait(api, "thread", "one")
            sender("brain/send", **message)
            assert wait(sender, "thread", "one")["reply"] == message["text"]
            sender("brain/send", **dict(message, eventId="two"))
            wait(sender, "thread", "two")
            evidence = json.loads(requests[-1][-1]["content"])
            assert evidence["history"] == [dict(message=message["text"], reply=message["text"])]
            assert "private build" not in str(requests[-1])
            assert not evidence["memories"]
            api("brain/send", eventId="hold", conversationId="local", text="hold admission")
            try:
                assert started.wait(15)
                queued = dict(message, eventId="three", text="do not dispatch")
                assert sender("brain/send", **queued)["state"] == "queued"
                second = activate("Review deployments")
            finally:
                resume.set()
            failed = wait(sender, "thread", "three", "failed")
            assert failed["reason"] == "forbidden" and not failed["runId"]
            assert sender("brain/send", **queued) == failed
            assert api("token/inspect", id=parent["grant"]["id"])["remainingInputs"] == 0
            rejected("forbidden", sender, "brain/send", **dict(message, eventId="four"))
        fresh = api("token/create", brainVersion=second, approveCustomBrain=True, **rules)
        with client(api, fresh["token"]) as sender:
            sender("brain/send", **message)
            wait(sender, "thread", "one")
            assert not json.loads(requests[-1][-1]["content"])["history"]
            rejected("forbidden", sender, "brain/history", conversationId="thread",
                     grantId=grant["grant"]["id"])
            api("token/revoke", id=fresh["grant"]["id"])
            rejected("unauthorized", sender, "brain/send", **message)
        receipt, = api("brain/history", grantId=fresh["grant"]["id"],
                       conversationId="thread", eventId="one")
        assert receipt["reply"] == message["text"]
        assert "do not dispatch" not in str(requests)

        search = dict(row("lookup", "Agent records", "", [route("done", "Done", "result")]),
                      configuration=dict(method="search"),
                      value=dict(kind="literal", value='{"query":"private"}'))
        worker = typed_graph("lookup", [search, ret("result", "ports.lookup.done")])
        binding = "workflow:lookup@" + publish(api, worker)["basis"]
        for kind in ("Call workflow", "Managed Agent"):
            call, returns = caller(api, "lookup", kind, binding)
            name = "nested-" + kind.split()[0].lower()
            revision = publish(api, typed_graph(name, [call, *returns]))["basis"]
            api("brain/activate", workflow=name, version=revision)
            rejected("incompatible_integration", api, "token/create",
                     brainVersion=revision, approveCustomBrain=True, **rules)


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        custom_brains(Path(folder))
