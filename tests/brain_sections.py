"""Verify preferred input, whole dialogue exchanges and Host tool history."""
import json
from pathlib import Path
import tempfile

from brain import provider, wait
from execution_pressure import iterations
from brain_context import reason
from workflow_invocation import host, publish


def dialogue(root):
    turns = []

    def chat(request):
        turns.append(json.loads(request["messages"][-1]["content"]))
        return dict(role="assistant", content="Understood")

    with provider(root, chat=chat) as (config, _):
        path = Path(config["ORUX_MODEL_PROFILES"])
        profile, = json.loads(path.read_text())
        profile.update(Sections=dict(preferredTokens=1), ContextTokens=8192, OutputCap=512)
        path.write_text(json.dumps([profile]))
        with host(root, True, configuration=config) as api:
            api("brain/setup", model="check", identity="Developer", instructions="Help.")
            for event, text in [("a", "Option B"), ("b", "Correction. Use C"), ("c", "Which?")]:
                api("brain/send", conversationId="work", eventId=event, text=text)
                run = wait(api, "work", event)["runId"]
                assert turns[-1]["message"] == text
            _, row = api("execution/models", executionId=run)["items"]
            s = row["sections"]
            print(s, flush=True)
            assert s["preferred"] == 1 and s["ceiling"] == 7680 and s["managerRevision"]
            assert s["sources"]["firstTurn"] == s["sources"]["turnCount"] == 1
            assert s["before"]["conversation"] > s["after"]["conversation"] > 0
            assert s["fixedTokens"] + sum(s["after"].values()) > 1
            assert turns[-1]["recent"] == [dict(eventId="b", message="Correction. Use C",
                                                  reply="Understood")]
        with host(root, True, configuration=config) as api:
            assert len(api("brain/history", conversationId="work")) == 3
            assert api("execution/models", executionId=run)["items"][-1]["sections"] == s
            draft = api("workflow/manage/get", id="orux-brain")["draft"]
            manager = reason(draft["design"])["contextWorkflow"]
            manager["sections"] = dict(preferredPercent=75, shares=dict(
                conversation=30, memory=10, work=20, execution=40))
            revision = publish(api, draft["design"], draft["revision"])["basis"]
            api("brain/activate", workflow="orux-brain", version=revision)
            api("brain/send", conversationId="work", eventId="d", text="Continue")
            later = wait(api, "work", "d")["runId"]
            _, row = api("execution/models", executionId=later)["items"]
            assert row["sections"]["preferred"] == 6144
            assert [t["eventId"] for t in turns[-1]["recent"]] == ["a", "b", "c"]


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        dialogue(Path(folder))
    with tempfile.TemporaryDirectory() as folder:
        iterations(Path(folder), count=201, preference=3900)
