"""Open a disposable edited installation from the previous Orux.AI executable."""
from pathlib import Path
import sys
import tempfile

from brain import wait
from workflow_invocation import host, publish


def upgrade(state, previous):
    with host(state, True, binary=previous) as api:
        api("brain/setup", identity="Maintainer", model="default", instructions="Coordinate")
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

    with host(state, True) as api:
        status = api("brain/status")
        assert status["profile"] == "none" and status["version"] == version
        draft = api("workflow/manage/get", id="orux-brain")["draft"]
        assert draft["design"]["title"] == "Operator edits"
        assert not any(r.get("brainShell") for r in draft["design"]["rows"])
        old = next(row for row in draft["design"]["rows"] if row["id"] == "reason")
        assert old["instructions"] == "Respond in short sentences."
        template = api("brain/template")
        template["title"] = draft["design"]["title"]
        assert any(r.get("brainShell") for r in template["rows"])
        assert any("orux predict" in row.get("instructions", "") for row in template["rows"])
        current = publish(api, template, draft["revision"])["basis"]
        assert api("brain/activate", workflow="orux-brain", version=current)["profile"] == "none"
        assert api("brain/profile", profile="sandbox")["version"] == current
        api("brain/send", conversationId="after", eventId="after", text="UTC for reports")
        assert wait(api, "after", "after")["sources"][0]["runId"] == first["runId"]
        assert api("brain/profile", profile="none")["version"] == current
        restored = api("brain/restore", target="previous")
        assert restored["profile"] == "none" and restored["version"] == version


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as directory:
        upgrade(Path(directory), Path(sys.argv[1]).resolve())
    print("Edited brain upgrade, explicit template adoption, recall and rollback passed.")
