"""Exercise scheduled partial windows, scoped retrieval, rejection and linked overviews."""
import json
from pathlib import Path
import tempfile
from brain import provider, wait
from callable_brain import call
from discovery import until
from workflow_invocation import host


def exercise(root, progressive=False, presentation=None):
    saved, seen, failures = [], {}, []
    def chat(request):
        messages = request["messages"]
        view = json.loads(next(m["content"] for m in messages if m["role"] == "user"))
        if view["stage"] != "discovery":
            event = view["eventId"]
            seen[event] = view
            if progressive and event == "check":
                try:
                    return navigate(view, messages)
                except Exception as ex:
                    import traceback
                    traceback.print_exc()
                    failures.append(repr(ex))
                    return dict(role="assistant", content="Failed")
            if event == "excluded" and messages[-1]["role"] != "tool":
                return call("attend", contextId="private", objective="Test", retain=False)
            return dict(role="assistant", content="OK")
        try:
            result = worker(view, messages)
            if result:
                result["tool_calls"][0]["id"] += str(len(messages))
                return result
        except Exception as ex:
            failures.append(str(ex))
            print("fixture failure", str(ex)[:500], flush=True)
        return dict(role="assistant", content="Done")

    def navigate(view, messages):
        history = view["experience"]
        step = sum(m["role"] == "tool" for m in messages)
        def read(query):
            result = call("recall", query=query)
            result["tool_calls"][0]["id"] += str(step)
            return result
        if not step:
            if presentation:
                assert history["compacted"]["description"]
            assert "search:" in history["navigation"]
            return read("open:" + history["compacted"]["id"])
        result = json.loads(json.loads(messages[-1]["content"])["value"])
        if step == 1:
            data = result["experience"]
            assert data.get("children") or data.get("eventId") == "old", data
            return read("search:Larch")
        if step == 2:
            assert result["experience"], result
            return read("open:" + saved[-1]["id"])
        if step == 3:
            doc = next(d for d in result["documents"] if d["id"] == saved[-1]["id"])
            assert doc["links"][0]["id"] == saved[0]["id"], doc
            if presentation:
                detailed = presentation == "descriptive"
                assert doc["title"] == "Larch" and doc["description"] == "Configuration history"
                assert "45" in doc["evidence"]["content"], doc
                assert len(doc["sources"]) == 3, doc
                for ref in [*doc["links"], *doc["sources"], *doc["revisions"]]:
                    assert ("description" in ref) == detailed and ("title" in ref) == detailed, ref
                assert doc["revisions"][0]["kind"] == "previous"
                assert "111" not in str(doc), doc
                return read("open:" + doc["revisions"][0]["id"])
            return read("open:event:" + doc["evidenceEvents"][-1])
        if presentation and step == 4:
            prior = result["experience"]
            assert prior["revision"] == 1 and "44" in prior["evidence"]["content"], prior
            assert prior["index"]["revisions"][0]["kind"] == "next"
            return read("open:" + prior["index"]["sources"][-1]["id"])
        if presentation and step == 5:
            middle = result["experience"]
            assert middle["eventId"] == "new", middle
            assert [v["kind"] for v in middle["neighbours"]] == ["previous", "next"], middle
            assert "111" not in str(middle)
            return read("open:" + middle["neighbours"][-1]["id"])
        assert result["experience"]["eventId"] == "last", result
        return dict(role="assistant", content="OK")

    def worker(view, messages):
        rows = view["window"]
        step = sum(m["role"] == "tool" for m in messages)
        value = {}
        if step:
            value = json.loads(json.loads(messages[-1]["content"])["value"])
            print("response", step, str(value)[:240], flush=True)
        def write(sources, **extra):
            if presentation and view["origin"] != "old":
                return call("encode", name="orux.overview", version=1, sources=sources,
                            payload=dict(title="Larch", description="Configuration history",
                                         content=rows[-1]["message"]), **extra)
            return call("encode", finding=rows[-1]["message"], scope="Larch",
                        uncertainty="Observed", sources=sources, **extra)
        if view["origin"] == "old":
            if not step:
                return write([rows[0]["id"] if progressive else "old"])
        elif view["origin"] == "new":
            if step == 0:
                return write(["event:old" if progressive else "old", "new"])
            if step == 1:
                assert not value["persisted"] and value["error"] == "evidence_unavailable", value
                return call("recall", query="event:excluded")
            if step == 2:
                assert value["experience"].get("unavailable"), value
                return call("recall", query="open:event:old" if progressive else "event:old")
            if step == 3:
                assert value["experience"]["eventId"] == "old", value
                return call("recall", query=saved[0]["id"])
            if step == 4:
                assert saved[0]["id"] in str(value), value
                sources = ["event:old", rows[0]["id"]] if progressive else ["old", "new"]
                return write(sources, links=[dict(kind="supports", id=saved[0]["id"])])
        else:
            if step == 0:
                return call("recall", query=saved[-1]["id"])
            if step == 1:
                return write(["last"], id=saved[-1]["id"], expectedRevision=1)
        assert value["persisted"], value
        saved.append(value)

    def send(event, text):
        api("brain/send", conversationId="work", eventId=event, text=text)
        wait(api, "work", event)

    with provider(root, chat=chat, window=32768) as (config, _):
        config.update(ORUX_EXPERIMENT_WINDOW_TURNS="8", ORUX_EXPERIMENT_FLUSH_SECONDS="2",
                      ORUX_EXPERIMENT_EXPERIENCE_BYTES="16384", ORUX_EXPERIMENT_INDEX="maintenance")
        if progressive:
            config.update(ORUX_EXPERIMENT_EXPERIENCE_BYTES="512", ORUX_EXPERIMENT_INDEX=presentation or "progressive")
        with host(root, True, configuration=config) as api:
            api("brain/setup", model="check", identity="Engineer", instructions="Help.")
            api("brain/discovery-install", intake="automatic")
            send("excluded", "Larch secret 111")
            send("old", "Larch uses pool 42." + (" Previous stable configuration." * 6 if progressive else ""))
            assert not api("brain/discovery")["items"]
        with host(root, True, configuration=config) as api:
            api("brain/discovery-control", action="resume")
            for i, event in enumerate(("old", "new", "last"), 1):
                if event != "old":
                    send(event, f"Larch now uses pool {42+i}.")
                until(lambda: len(saved) == i or failures)
                assert not failures, failures
                until(lambda: all(q["state"] == "done" for q in api("brain/discovery")["items"]))
            assert saved[1]["links"][0]["id"] == saved[0]["id"]
            assert saved[2]["id"] == saved[1]["id"] and saved[2]["revision"] == 2
            send("check", "What Larch pool applies?")
            cards = seen["check"]["experience"]["memoryIndex"]
            if progressive:
                assert not failures, failures
                assert any(c["id"] == saved[-1]["id"] and "links" not in c for c in cards), cards
                return
            assert any("event:last" in c.get("sources", []) and c["links"] for c in cards), cards


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        exercise(Path(folder))
