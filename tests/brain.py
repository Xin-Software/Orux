"""Exercise the editable brain through the running AI service."""
from contextlib import contextmanager
import tempfile
import time
from pathlib import Path

from operator_memory import rejected
from workflow_invocation import host, publish


def wait(api, thread, event, state="handled"):
    for _ in range(200):
        history = api("brain/history", conversationId=thread)
        item = next(item for item in history if item["eventId"] == event)
        if item["state"] not in ("queued", "running"):
            assert item["state"] == state, item
            return item
        time.sleep(.05)
    raise AssertionError(history)


def exercise(state):
    first = dict(eventId="one", conversationId="a", text="Use UTC for incident reports.", remember=True)
    with host(state, True) as api:
        assert not api("brain/status")["configured"]
        status = api("brain/setup", template="sequential", identity="Atlas", instructions="Coordinate incident reviews.", model="default")
        assert status["enabled"] and status["workflow"] == "orux-brain"
        assert api("workflow/manage/get", id=status["workflow"])["published"] == status["version"]
        api("brain/send", **first)
        assert api("brain/send", **first)["eventId"] == "one"
        rejected("idempotency_conflict", api, "brain/send", **{**first, "text": "changed"})
        saved = wait(api, "a", "one")
        api("brain/send", conversationId="a", eventId="two", text="PRIVATE-MARKER")
        wait(api, "a", "two")
    with host(state, True) as api:
        assert api("brain/send", **first)["runId"] == saved["runId"]
        api("brain/send", conversationId="b", eventId="three", text="Write an incident report")
        result = wait(api, "b", "three")
        assert result["sources"] == [dict(runId=saved["runId"], revision=1)], result
        assert "UTC" in result["reply"] and "PRIVATE-MARKER" not in result["reply"], result
        assert len(api("brain/history", conversationId="a")) == 2
        previous = api("brain/status")
        rejected("brain_already_configured", api, "brain/setup", template="sequential",
                 identity="Other", instructions="Other", model="default")
        rejected("protected_brain_session", api, "run/submit",
                 sessionId=api("run/get", runId=saved["runId"])["sessionId"],
                 input={"value": "Injected"}, idempotencyKey="inject")
        graph = api("workflow/manage/get", id="orux-brain")
        design = graph["draft"]["design"]
        design["title"] = "New coordinator"
        publish(api, design, graph["draft"]["revision"])
        version = api("workflow/manage/get", id="orux-brain")["published"]
        assert version != previous["version"]
        assert api("brain/status")["version"] == previous["version"]
        api("brain/activate", workflow="orux-brain", version=version)
        api("memory/save", runId=saved["runId"], text="Report incident times locally", expectedRevision=1)
        api("brain/send", conversationId="c", eventId="updated", text="Write an incident report")
        current = wait(api, "c", "updated")
        assert "locally" in current["reply"] and "UTC" not in current["reply"]
        assert api("run/get", runId=current["runId"])["workflowVersion"] == version
        assert api("brain/restore", target="previous")["version"] == previous["version"]
        for title in ("Untried", "Another untried revision"):
            draft = api("workflow/manage/get", id="orux-brain")["draft"]
            design["title"] = title
            publish(api, design, draft["revision"])
            untried = api("workflow/manage/get", id="orux-brain")["published"]
            api("brain/activate", workflow="orux-brain", version=untried)
        assert api("brain/restore", target="previous")["version"] == previous["version"]
        rejected("incompatible_brain", api, "brain/activate", workflow="wrong", version=version)
        api("brain/disable")
        rejected("brain_disabled", api, "brain/send", conversationId="a", eventId="four", text="hello")
        assert api("brain/restore", target="default")["enabled"]


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        exercise(Path(folder))


@contextmanager
def provider(state, controls=None, respond=None, *, chat=None, window=8192, live_subjects=False):
    import json
    from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
    from threading import Event, Thread

    messages = []
    started, resume = controls or (Event(), Event())

    class Provider(BaseHTTPRequestHandler):
        def do_GET(self):
            data = json.dumps(dict(data=[dict(id="check", context_length=window)])).encode()
            self.send_response(200)
            self.send_header("Content-Type", "application/json")
            self.send_header("Content-Length", str(len(data)))
            self.end_headers()
            self.wfile.write(data)

        def log_message(self, *args):
            pass

        def do_POST(self):
            request = json.loads(self.rfile.read(int(self.headers["Content-Length"])))
            if self.path == "/v1/responses":
                messages.append(request["input"])
                payload = json.dumps(chat(request)).encode()
                self.send_response(200)
                self.send_header("Content-Type", "application/json")
                self.send_header("Content-Length", str(len(payload)))
                self.end_headers()
                self.wfile.write(payload)
                return
            assert self.path == "/v1/chat/completions"
            messages.append(request["messages"])
            turn = {} if chat else json.loads(messages[-1][-1]["content"])
            # Script the isolated subject call separately from the task-specific chat fixture.
            # Keep the request and its usage in the trace. Live evaluations handle both calls.
            if (not live_subjects and not request.get("tools")
                    and any("Identify the subject of the current message" in str(m["content"])
                            for m in messages[-1] if m["role"] in ("system", "developer"))):
                view = json.loads(messages[-1][-1]["content"])
                assert set(view) == {"message", "recent"} and view["recent"]
                assert all(set(t) == {"message", "reply"} for t in view["recent"])
                content = dict(role="assistant", content="Synthetic subject") if chat else "Synthetic subject"
            elif chat:
                content = chat(request)
            elif respond:
                content = respond(turn)
            elif turn.get("stage") == "attention":
                content = "{}"
            elif turn.get("stage") == "prediction":
                content = json.dumps(dict(evaluation="unknown", explanation="Await verification."))
            else:
                content = turn["message"]
            if content == "hold admission":
                started.set()
                assert resume.wait(20)
            answer = content if chat else dict(role="assistant", content=content)
            usage = dict(prompt_tokens=10, completion_tokens=6, total_tokens=16)
            if isinstance(answer, tuple):
                answer, usage = answer
            payload = json.dumps(dict(id="turn", object="chat.completion", created=1,
                model="check", choices=[dict(index=0, message=answer,
                    finish_reason="tool_calls" if answer.get("tool_calls") else "stop")],
                usage=usage)).encode()
            self.send_response(200)
            self.send_header("Content-Type", "application/json")
            self.send_header("Content-Length", str(len(payload)))
            self.end_headers()
            try:
                self.wfile.write(payload)
            except (BrokenPipeError, ConnectionResetError):
                # Recovery tests stop the host during an active model request.
                pass

    with ThreadingHTTPServer(("127.0.0.1", 0), Provider) as server:
        Thread(target=server.serve_forever, daemon=True).start()
        models = state / "models.json"
        models.write_text(json.dumps([dict(Id="check", Provider="openai", Model="check",
            Workflows=["orux-brain", "reflect", "evaluate", "consolidate", "orux-discovery", "explore"], ChatSimulator=True, SimulatorPort=server.server_port)]))
        try:
            yield {"ORUX_MODEL_PROFILES": str(models)}, messages
        finally:
            server.shutdown()


def provider_checks(state, queue_probe=None):
    from threading import Event
    started, resume = Event(), Event()
    import json

    with provider(state, (started, resume)) as (configuration, messages):
        with host(state, True, configuration=configuration) as api:
            api("brain/setup", template="sequential", identity="Atlas", instructions="Coordinate reviews.", model="check")
            if queue_probe:
                try:
                    queue_probe(api, started, resume)
                    turns = [json.loads(m[-1]["content"]) for m in messages]
                    assert len([t for t in turns if not t.get("stage")]) == 2
                    assert all(t.get("stage") in (None, "attention") for t in turns)
                finally:
                    resume.set()
                return
            api("brain/send", eventId="start", conversationId="first", text="hello")
            wait(api, "first", "start")
            assert any("Atlas" in m["content"] and "Coordinate reviews." in m["content"]
                       for m in messages[0] if m["role"] == "system"), messages
            api("brain/send", eventId="skip", conversationId="first",
                text=json.dumps(dict(disposition="ignored", reason="duplicate")))
            assert wait(api, "first", "skip", "ignored")["reason"] == "duplicate"
            for i in range(3):
                api("brain/send", eventId=str(i), conversationId="first",
                    text=json.dumps(dict(disposition="deferred")))
                wait(api, "first", str(i), "failed")
            assert not api("brain/status")["enabled"]
            assert api("brain/restore", target="default")["enabled"]
            time.sleep(1.2)
            assert len(messages) == 9
            assert [json.loads(m[-1]["content"]).get("stage") for m in messages] == (
                [None] + ["attention", None] * 4)


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        provider_checks(Path(folder))


def recovery(state):
    def rss(api):
        status = Path("/proc") / str(api.pid) / "status"
        if status.exists():
            print(next(line for line in status.read_text().splitlines() if line.startswith("VmRSS")))
    event = dict(conversationId="safety", text="Use UTC for reports.", remember=True, eventId="receipt")
    with host(state, True) as api:
        api("brain/setup", template="sequential", identity="Atlas", instructions="Answer directly", model="default")
        rss(api)
        api("brain/send", **event)
    with host(state, True) as api:
        duplicate = api("brain/send", **event)
        for _ in range(100):
            outcome, = api("brain/history", conversationId="safety")
            if outcome["state"] not in ("queued", "running"):
                break
            time.sleep(.1)
        assert outcome["state"] in ("handled", "uncertain"), outcome
        rss(api)
        assert api("brain/send", **event)["runId"] == outcome["runId"]
        if duplicate["runId"]:
            assert duplicate["runId"] == outcome["runId"]
        assert len(api("memory/search")["items"]) == int(outcome["state"] == "handled")


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        recovery(Path(folder))


def installation_recovery(state):
    import sqlite3
    from workflow_invocation import state_directory

    settings = dict(identity="Atlas", instructions="Review", model="default")
    with host(state, True) as api:
        original = api("brain/setup", template="sequential", **settings)
    # Recreate the boundary between publication and the configuration commit.
    with sqlite3.connect(state_directory(state) / "orux.db") as db:
        db.execute("DELETE FROM brain_config")
    with host(state, True) as api:
        rejected("brain_workflow_exists", api, "brain/setup", template="sequential", **settings)
    with sqlite3.connect(state_directory(state) / "orux.db") as db:
        db.execute("INSERT INTO brain_install(id) VALUES(1)")
    with host(state, True) as api:
        rejected("brain_workflow_exists", api, "brain/setup", template="sequential", **dict(settings, model="other"))
        assert api("brain/setup", template="sequential", **settings)["version"] == original["version"]


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        installation_recovery(Path(folder))
