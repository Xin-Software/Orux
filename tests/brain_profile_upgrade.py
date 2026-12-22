"""Open a disposable edited installation from the previous Orux.AI executable."""
import json
from pathlib import Path
import sys
import tempfile

from brain import provider, wait
from callable_brain import call
from operator_memory import rejected
from workflow_invocation import host, publish


def upgrade(state, previous):
    def chat(request):
        last = request["messages"][-1]
        if last["role"] == "tool":
            assert "Use UTC for reports" in last["content"]
            return dict(role="assistant", content="UTC")
        turn = json.loads(last["content"])
        if turn["eventId"] == "after":
            return call("recall", query="UTC")
        return dict(role="assistant", content="Saved")

    with provider(state, chat=chat) as (config, _):
        exercise(state, previous, config)


def exercise(state, previous, config):
    with host(state, True, binary=previous, configuration=config) as api:
        api("brain/setup", identity="Maintainer", model="check", instructions="Coordinate")
        draft = api("workflow/manage/get", id="orux-brain")["draft"]
        design = dict(draft["design"], title="Operator edits")
        reason = next(row for row in design["rows"] if row["id"] == "reason")
        reason.pop("brainShell", None)
        reason["instructions"] = "Respond in short sentences."
        version = publish(api, design, draft["revision"])["basis"]
        api("brain/activate", workflow="orux-brain", version=version)
        api("brain/send", conversationId="before", eventId="before",
            text="Use UTC for reports", remember=True)
        first = wait(api, "before", "before")

    with host(state, True, configuration=config) as api:
        status = api("brain/status")
        assert status["profile"] == "none" and status["version"] == version
        draft = api("workflow/manage/get", id="orux-brain")["draft"]
        assert draft["design"]["title"] == "Operator edits"
        assert not any(r.get("brainShell") for r in draft["design"]["rows"])
        old = next(row for row in draft["design"]["rows"] if row["id"] == "reason")
        assert old["instructions"] == "Respond in short sentences."
        assert not api("brain/discovery")["configured"]
        if any(t.startswith("workflow:budget@") for row in draft["design"]["rows"]
               for t in row.get("tools") or []):
            rejected("missing_or_incompatible_callable: progress", api, "brain/template")
            preview = api("brain/template", install=True)
            for capability, field in (("attend", "search"), ("interest", "priority")):
                graph = api("brain/template", capability=capability)
                assert field in graph["callable"]["input"]["contract"]["properties"]
                old = api("workflow/manage/get", id=capability)
                pin = "workflow:" + capability + "@" + old["published"]
                assert pin in str(preview)
                publish(api, graph, old["draft"]["revision"])
                assert api("brain/status")["version"] == version
                assert pin not in str(api("brain/template"))
        elif any(t.startswith("workflow:interest@") for row in draft["design"]["rows"]
               for t in row.get("tools") or []):
            rejected("missing_or_incompatible_callable: progress", api, "brain/template")
        elif any(row.get("tools") for row in draft["design"]["rows"]):
            rejected("missing_or_incompatible_callable: interest", api, "brain/template")
        else:
            rejected("missing_or_incompatible_callable: attend", api, "brain/template")
        template = api("brain/template", install=True)
        assert template == api("brain/template", install=True)
        assert api("brain/status")["version"] == version
        assert api("workflow/manage/get", id="orux-brain")["draft"] == draft
        template["title"] = draft["design"]["title"]
        assert any(r.get("brainShell") for r in template["rows"])
        assert any(t.startswith("workflow:predict@") for row in template["rows"] for t in (row.get("tools") or []))
        current = publish(api, template, draft["revision"])["basis"]
        assert api("brain/activate", workflow="orux-brain", version=current)["profile"] == "none"
        assert api("brain/profile", profile="sandbox")["version"] == current
        api("brain/send", conversationId="after", eventId="after", text="UTC for reports")
        assert wait(api, "after", "after")["sources"][0]["runId"] == first["runId"]
        assert api("brain/profile", profile="none")["version"] == current
        restored = api("brain/restore", target="previous")
        assert not api("brain/discovery")["configured"]
        installed = api("brain/discovery-install")
        assert installed["paused"] and not installed["items"]
        assert restored["profile"] == "none" and restored["version"] == version


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as directory:
        upgrade(Path(directory), Path(sys.argv[1]).resolve())
    print("Edited brain upgrade, explicit template adoption, recall and rollback passed.")
