"""Use independent record activities without a command environment or model."""
import json
import tempfile
from pathlib import Path

from brain import wait
from workflow_invocation import host, publish, ret, route, row, typed_graph


def apply(api, event, method, request, *, read=False):
    def activity(key, operation, payload, target):
        return dict(row(key, "Agent records", "", [route("done", "Done", target)]),
                    configuration=dict(method=operation),
                    value=dict(kind="literal", value=json.dumps(payload)))

    rows = [activity("write", method, request, "result"), ret("result", "ports.write.done")]
    if read:
        rows.insert(0, activity("see", "recall", {"query": "Zephyr"}, "write"))
    version = publish(api, typed_graph(event, rows))["basis"]
    api("brain/activate", workflow=event, version=version)
    api("brain/send", conversationId="thread", eventId=event, text="Zephyr")
    return json.loads(wait(api, "thread", event)["reply"])


def exercise(state):
    finding = dict(finding="Zephyr needs explicit mode", scope="site", uncertainty="one sample")
    with host(state, True) as api:
        api("brain/setup", identity="Atlas", instructions="Investigate.", model="default")
        invalid = apply(api, "invented", "remember", dict(finding, sources=["not-observed"]))
        assert invalid == {"error": "invalid_evidence"}
        assert not api("document/search", query="Zephyr")["items"]
        first = apply(api, "capture", "remember", finding)
        assert first["payload"] == finding and first["evidenceEvents"] == ["capture"]
        assert api("document/search", query="Zephyr")["items"] == [first]
    with host(state, True) as api:
        opposite = apply(api, "contrary", "remember", dict(finding, finding="Zephyr works on auto"))
        assert len(api("document/search", query="Zephyr")["items"]) == 2
        proposal = dict(finding, links=[dict(kind="supports", id=first["id"]),
                                        dict(kind="contradicts", id=opposite["id"])])
        assert apply(api, "blind", "encode", proposal) == {"error": "evidence_conflict"}
        lesson = apply(api, "combine", "encode", proposal, read=True)
        assert lesson["evidenceEvents"] == ["capture", "contrary"]
        correction = dict(proposal, id=lesson["id"], expectedRevision=1, uncertainty="version dependent")
        unseen = apply(api, "unread", "encode", correction)
        assert unseen["error"] == "document_conflict" and unseen["current"] == lesson
        revised = apply(api, "correct", "encode", correction, read=True)
        assert revised["revision"] == 2 and revised["evidenceEvents"] == lesson["evidenceEvents"]
        stale = apply(api, "outdated", "encode", correction, read=True)
        assert stale["error"] == "document_conflict" and stale["current"] == revised
        assert api("document/read", id=lesson["id"], revision=1) == lesson
        assert api("document/read", id=lesson["id"]) == revised
        update = dict(finding, id=lesson["id"], expectedRevision=2)
        retained = apply(api, "retain", "encode", update, read=True)
        assert retained["links"] == proposal["links"]
        assert retained["evidenceEvents"] == ["capture", "contrary", "retain"]
        custom = dict(name="compatibility", version=1, schema=dict(type="object",
            properties={"driver": dict(type="string")}, required=["driver"]))
        assert apply(api, "structure", "define", custom)["schema"] == custom["schema"]
        sample = dict(name="compatibility", version=1, payload=dict(driver="Zephyr"))
        saved = apply(api, "writecustom", "encode", sample)
        assert saved["payload"] == sample["payload"]
        api("document/forget", id=first["id"], expectedRevision=1)
        assert first["id"] not in [d["id"] for d in api("document/search", query="Zephyr")["items"]]
        forgotten = apply(api, "removed", "encode", proposal, read=True)
        assert forgotten == {"error": "unknown_document"}


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        exercise(Path(folder))


def independent(state):
    """An independent inference receives one topic snapshot. Only the coordinator can save it."""
    from threading import Event
    from brain import provider
    from workflow_invocation import finish, ref
    from delegate_workflow import notifications

    started, resume = Event(), Event()
    snapshots = []

    def compare(snapshot):
        snapshots.append(snapshot)
        started.set()
        assert resume.wait(20)
        old, = snapshot["documents"]
        return json.dumps(dict(old["payload"], finding="Try automatic selection",
                               id=old["id"], expectedRevision=old["revision"]))

    with provider(state, respond=compare) as (config, _):
        profiles = Path(config["ORUX_MODEL_PROFILES"])
        model, = json.loads(profiles.read_text())
        model["Workflows"].append("independent")
        profiles.write_text(json.dumps([model]))
        config["ORUX_EXECUTION_SLOTS"] = "2"
        with host(state, True, configuration=config) as api:
            reserved = dict(name="orux.discovery", version=1, schema={"type":"object"})
            api("document/define", **reserved)
            api("brain/setup", template="sequential", identity="Atlas", instructions="Check.", model="default")
            initial = dict(finding="Zephyr supports automatic mode", scope="site", uncertainty="low")
            lesson = apply(api, "source", "encode", initial)
            collision = apply(api, "other", "remember", dict(initial, finding="Unrelated evidence"))
            assert collision == {"error": "protected_definition"}
            assert api("document/type", name="orux.discovery", version=1)["schema"] == reserved["schema"]
            apply(api, "extra", "encode", dict(initial, finding="Unrelated evidence"))
            think = dict(row("think", "Managed Inference", "", [route("done", "Done", "result")]),
                         model="check", instructions="Compare only these observations.",
                         value=ref("ports.entry.done"))
            child = typed_graph("independent", [think, ret("result", "ports.think.done")],
                                grants=["model/check", "provider/openai"])
            binding = "workflow:independent@" + publish(api, child)["basis"]
            choose = dict(row("choose", "Agent records", "", [route("done", "Done", "launch")]),
                          configuration=dict(method="compare"),
                          value=dict(kind="literal", value='{"compare":"Zephyr"}'))
            launch = dict(row("launch", "Delegate workflow", "", [route("done", "Accepted", "ret")]),
                          tools=[binding], value=ref("ports.choose.done"))
            parent = typed_graph("compare-work", [choose, launch, ret("ret", "ports.launch.done")])
            api("brain/activate", workflow="compare-work", version=publish(api, parent)["basis"])
            try:
                api("brain/send", conversationId="work", eventId="check", text="Check this site")
                receipt = json.loads(wait(api, "work", "check")["reply"])
                assert receipt["status"] == "accepted" and started.wait(10)
                assert snapshots[0]["documents"] == [lesson]
                assert "Unrelated evidence" not in json.dumps(snapshots)
                corrected = apply(api, "correction", "encode", dict(initial,
                    id=lesson["id"], expectedRevision=1, finding="Zephyr requires manual mode"), read=True)
                assert corrected["revision"] == 2
                api("brain/restore", target="default")
            finally:
                resume.set()
            proposal = json.loads(finish(api, receipt["runId"])["result"])
            event, = notifications(api, "work", 1, "check")
            assert event["runId"] == receipt["runId"]
            conflict = apply(api, "submit", "encode", proposal, read=True)
            assert conflict["current"] == corrected
            assert api("document/read", id=lesson["id"]) == corrected


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        independent(Path(folder))


def callable_discovery(state):
    from callable_brain import call, provider, send

    captured = []
    turns = []
    comparisons = []

    def chat(request):
        message = request["messages"][-1]
        if message["role"] == "tool":
            result = json.loads(message["content"])["value"]
            if message["tool_call_id"] == "call_remember":
                captured.append(json.loads(result))
                return call("consolidate", compare="Zephyr")
            if message["tool_call_id"] == "call_consolidate" and result != "No conclusion":
                return call("encode", **json.loads(result))
            return dict(role="assistant", content="Checked")
        turn = json.loads(message["content"])
        if "documents" in turn:
            comparisons.append(turn)
            content = "No conclusion" if len(comparisons) == 1 else json.dumps(dict(
                finding="Use Wednesday for Zephyr", scope="site", uncertainty="current schedule",
                links=[dict(kind="supports", id=turn["documents"][0]["id"])]))
            return dict(role="assistant", content=content)
        turns.append(turn)
        if turn["eventId"] == "change":
            return call("remember", finding="Zephyr changed to Wednesday", scope="site",
                        uncertainty="future dates unknown", sources=[])
        if turn["eventId"] == "resume":
            return call("consolidate", compare="Zephyr")
        return dict(role="assistant", content="OK")

    with provider(state, chat=chat) as (config, _):
        with host(state, True, configuration=config) as api:
            api("brain/setup", identity="Atlas", instructions="Check.", model="check")
            send(api, "change", "one", "Zephyr changed from Friday to Wednesday")
            assert comparisons[0]["documents"] == captured
            assert captured[0]["evidenceEvents"] == ["change"]
            assert api("document/search", query="Zephyr")["items"] == captured
        with host(state, True, configuration=config) as api:
            send(api, "resume", "two", "Review the schedule")
            assert turns[-1]["discoveries"] == [dict(id=captured[0]["id"], revision=1, scope="site")]
            assert len(captured) == 1 and len(comparisons) == 2
            lesson, = api("document/search", name="orux.knowledge", query="Zephyr")["items"]
            assert lesson["evidenceEvents"] == ["change"]
            send(api, "next", "three", "Thanks")
            assert "discoveries" not in turns[-1]


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        callable_discovery(Path(folder))
