"""Track one objective across requests, a restart and an independent assessment."""
import json
from pathlib import Path
import tempfile

from brain import provider
from callable_brain import call
from cognition import send
from discovery import until
from workflow_invocation import host


def check(root):
    observed = {}
    work = {
        "repeat": ("task", dict(search="release bundle")),
        "missing": ("task", dict(objective="Deliver webhook", state="open", tokens=8500)),
        "mixed": ("task", dict(search="release", tokens=1000)),
        "negative": ("task", dict(id="hook", state="open", tokens=-1)),
        "rename": ("task", dict(id="hook", state="open", objective="Different work")),
        "first": ("task", dict(id="hook", objective="Deliver webhook", state="open",
                               elapsedMinutes=20, tokens=2000)),
        "second": ("task", dict(id="hook", state="completed", tokens=3000)),
        "audit": ("task", dict(id="hook")),
        "read": ("task", dict(search="webhook")),
        "routine": ("attend", dict(contextId="release")),
        "later": ("interest", dict(topic="Build", motivation="rare", opportunity="build",
                                   decision="defer")),
        "now": ("interest", dict(topic="Build", motivation="repeated", opportunity="build",
                                 decision="discover", estimateTokens=25, investmentTokens=50)),
    }

    def chat(request):
        messages = request["messages"]
        turn = json.loads(next(m["content"] for m in messages if m["role"] == "user"))
        if turn["stage"] == "discovery":
            observed["background"] = turn
        elif messages[-1]["role"] != "tool":
            observed[turn["eventId"] + "_view"] = turn
            name, args = work[turn["eventId"]]
            return call(name, **args)
        else:
            observed[turn["eventId"]] = messages[-1]["content"]
        return dict(role="assistant", content="Done")

    with provider(root, chat=chat) as (config, _):
        with host(root, True, configuration=config) as api:
            api("brain/setup", model="check", identity="Atlas", instructions="Answer.")
            assert api("brain/discovery-install", intake="agent")["intake"] == "agent"
            assert api("brain/discovery-install")["intake"] == "agent"
            send(api, "first", "a", "Handle the integration")
            send(api, "routine", "a", "Release bundle 1")
            assert not api("brain/discovery")["items"]
        with host(root, True, configuration=config) as api:
            send(api, "repeat", "new", "Release bundle 2")
            assert "comparableEffort" not in observed["repeat_view"]
            match, = json.loads(json.loads(observed["repeat"])["value"])
            comparable = match["comparableEffort"]
            assert comparable["requests"] == 1 and comparable["medianWorkTokens"] == 48
            assert comparable["medianInputTokens"] == 30 and comparable["medianOutputTokens"] == 18
            for key in ("missing", "mixed"):
                send(api, key, "a", "Record an incomplete estimate")
                assert "task_id_required" in observed[key], observed[key]
            send(api, "negative", "a", "Invalid estimate")
            assert "comparableEffort" not in observed["negative_view"]
            assert "invalid_task" in observed["negative"], observed
            send(api, "rename", "b", "Conflict")
            assert "objective_conflict" in observed["rename"], observed
            send(api, "second", "b", "Complete integration")
            send(api, "read", "c", "Compare")
            task, = json.loads(json.loads(observed["read"])["value"])
            assert task["state"] == "completed" and task["id"] == "hook", task
            assert [x["estimate"]["tokens"] for x in task["estimates"]] == [3000, 2000]
            effort = task["effort"]
            assert effort["stimuli"] == 2 and effort["inputTokens"] == 50, effort
            assert effort["elapsedSeconds"] >= effort["executionSpanSeconds"] > 0
            send(api, "later", "a", "Consider")
            assert api("brain/discovery")["items"][0]["state"] == "done"
            send(api, "now", "b", "Reconsider")
            assert observed["now_view"]["opportunities"]["deferred"][0]["opportunity"] == "build"
            api("brain/discovery-control", action="resume")
            until(lambda: "background" in observed)
            assert observed["background"]["interest"]["investmentTokens"] == 50
            assert observed["background"]["assessments"][0]["origins"] == 2
            until(lambda: all(i["state"] == "done" for i in api("brain/discovery")["items"]))
            send(api, "audit", "d", "Costs")
            costs, = observed["audit_view"]["opportunities"]["recentInvestigations"]
            assert costs["tokens"] == 16, costs
            assert costs["inputTokens"] == 10 and costs["outputTokens"] == 6
            assert api("brain/discovery-control", action="automatic")["intake"] == "automatic"
            assert api("brain/discovery-control", action="agent")["intake"] == "agent"


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as directory:
        check(Path(directory))
