"""Verify pinned, editable Context management across both brain layers."""
import json
from pathlib import Path
import tempfile

from brain import provider, wait
from callable_brain import call
from discovery import until
from workflow_invocation import host, publish, row, route, ref


def reason(graph):
    agent = next(r for r in graph["rows"] if r["id"] == "reason")
    assert agent["kind"] == "Custom Agent"
    assert agent["value"]["source"] == "ports.context.done"
    return agent


def edit_manager(api):
    draft = api("workflow/manage/get", id="manage-context")["draft"]
    graph = draft["design"]
    entry, result = graph["rows"]
    entry["routes"][0]["to"] = "annotate"
    annotation = dict(role="system", content=[dict(kind="text", text="Management marker")])
    append = dict(row("annotate", "Append Context", "", [route("done", "Done", result["id"])]),
                  value=dict(kind="object", properties=dict(context=ref("ports.entry.done"),
                             messages=dict(kind="literal", value=[annotation]))))
    result["value"] = ref("ports.annotate.done")
    graph["rows"].insert(1, append)
    return publish(api, graph, draft["revision"])["basis"]


def exercise(root):
    visits = []

    def chat(request):
        messages = request["messages"]
        turn = json.loads(next(m["content"] for m in messages if m["role"] == "user"))
        stage = turn["stage"]
        markers = sum(m.get("content") == "Management marker" for m in messages)
        visits.append((stage, markers))
        names = {t["function"]["name"] for t in request.get("tools", [])}
        assert "manage-context" not in names and "shell" not in names
        if markers == 1:
            if stage == "operator":
                return call("attend", contextId="release", objective="Release")
            return call("progress")
        if markers:
            assert markers == 2 and any(m["role"] == "tool" for m in messages)
        return dict(role="assistant", content="Done")

    with provider(root, chat=chat) as (config, messages):
        with host(root, True, configuration=config) as api:
            api("brain/setup", identity="Atlas", model="check", profile="none",
                instructions="Review releases.", discovery=True)
            api("brain/discovery-control", action="pause")
            graphs = ["orux-brain", "orux-discovery"]
            drafts = [api("workflow/manage/get", id=k)["draft"] for k in graphs]
            managers = [reason(d["design"])["contextWorkflow"] for d in drafts]
            assert managers[0] == managers[1]
            version = edit_manager(api)
            api("brain/send", conversationId="one", eventId="before", text="Thanks")
            first = wait(api, "one", "before")
            assert first["reply"] == "Done" and visits == [("operator", 0)]
            assert len(api("brain/resources", eventId="before")["items"]) == 1
            for key, draft in zip(graphs, drafts):
                reason(draft["design"])["contextWorkflow"] = dict(
                    binding="workflow:manage-context@" + version, outcome="done")
                updated = publish(api, draft["design"], draft["revision"])["basis"]
                op = "activate" if key == "orux-brain" else "discovery-activate"
                api("brain/" + op, workflow=key, version=updated)
        with host(root, True, configuration=config) as api:
            api("brain/send", conversationId="two", eventId="after", text="Check release")
            assert wait(api, "two", "after")["reply"] == "Done"
            api("brain/discovery-control", action="resume")
            until(lambda: any(i["state"] == "done" for i in api("brain/discovery")["items"]))
            assert visits == [("operator", 0), ("operator", 1), ("operator", 2),
                              ("discovery", 1), ("discovery", 2)], visits
            assert len(messages) == len(visits)


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        exercise(Path(folder))
