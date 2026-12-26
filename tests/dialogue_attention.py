"""Exercise automatic association, background review and fading without live inference."""
import json
from pathlib import Path
import tempfile

from brain import provider
from callable_brain import call
from cognition import send
from discovery import until
from workflow_invocation import host


def exercise(root):
    views, reviews = {}, []

    def chat(request):
        messages = request["messages"]
        turn = json.loads(next(m["content"] for m in messages if m["role"] == "user"))
        if turn["stage"] != "discovery":
            views[turn["eventId"]] = turn
        elif turn["origin"] == "change" and messages[-1]["role"] != "tool":
            reviews.append([s["event"] for s in turn["graph"]["turns"]])
            return call("relate", newer="change", older="old", previous="none",
                        kind="supersedes", confidence=90, expectedRevision=0,
                        basis="The release colour changed.", evidence=["old", "change"])
        return dict(role="assistant", content="OK")

    query = "Atlas deployment"
    with provider(root, chat=chat, window=32768) as (config, _):
        with host(root, True, configuration=config) as api:
            api("brain/setup", model="check", identity="Developer", instructions="Help.", historyLimit=2)
            api("brain/discovery-install", intake="automatic", hourly=96)
            send(api, "foreign", "other", query)
            send(api, "old", "team", query + " uses amber")
            send(api, "one", "team", "Build")
            send(api, "two", "team", "Test")
            send(api, "change", "team", query + " now uses green")
            send(api, "later", "team", "Review")
            send(api, "last", "team", "Publish")
            api("brain/discovery-control", action="resume")
            until(lambda: reviews and all(q["state"] == "done" for q in api("brain/discovery")["items"]))
            assert reviews == [["old", "change"]], reviews
            api("brain/discovery-control", action="pause")
        with host(root, True, configuration=config) as api:
            send(api, "probe", "team", query)
            cue = views["probe"]["memoryLink"]
            assert cue["from"] == "change" and cue["to"] == "old" and "green" in cue["source"]
            assert cue["origin"] == "discovery" and cue["kind"] == "supersedes"
            send(api, "other", "other", query)
            send(api, "negative", "team", "Atlas")
            assert "memoryLink" not in views["other"] and "memoryLink" not in views["negative"]
            send(api, "fade", "team", query)
            assert views["fade"]["memoryLink"]["strength"] < cue["strength"]
            api("brain/associate", newer="change", older="old", kind="supersedes", active=False)
            send(api, "withdrawn", "team", query)
            assert "memoryLink" not in views["withdrawn"]
            api("brain/associate", newer="change", older="old", kind="supersedes", active=True)
            send(api, "replacement", "team", "Use gold instead")
            api("brain/associate", newer="replacement", older="change", kind="supersedes", active=True)
            send(api, "chain", "team", query)
            assert views["chain"]["memoryLink"]["source"] == "Use gold instead"
            for i in range(12):
                send(api, "filler" + str(i), "team", "Unrelated")
            send(api, "cold", "team", query)
            assert "memoryLink" not in views["cold"]
            api("brain/focus", conversationId="team", contextId="private", objective="Private")
            send(api, "routed", "team", query)
            assert "memoryLink" not in views["routed"]
            print("Scoped Discovery association, restart, fading and withdrawal passed")


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        exercise(Path(folder))
