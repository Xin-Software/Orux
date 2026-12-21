"""Export measurements without raw content, credentials, commands or model output."""
import json
from pathlib import Path
import sys


def summary(data):
    result = {key: data.get(key) for key in (
        "profile", "scenario", "model", "passed", "firstFailed", "failure", "stages",
        "foreground", "discovery", "inputTokens", "outputTokens", "modelCalls", "toolCalls")}
    result["capacityStops"] = len(data.get("capacity", []))
    result["errors"] = [error.get("kind") for error in data.get("errors", [])]
    result["events"] = {}
    for key, event in data.get("events", {}).items():
        stats = {k: event.get(k) for k in (
            "state", "primed", "retrieved", "delivered", "applied", "corrected", "latencySeconds")}
        stats["exits"] = [action["exit"] for action in event["actions"]]
        stats["cues"] = [r["relevant"] for r in event.get("reminders", [])]
        result["events"][key] = stats
    for phase in ("before", "initial", "revised"):
        result[phase] = [
            {"type": doc["name"] if doc["name"] in (
                "orux.procedure", "orux.cue", "orux.knowledge", "orux.discovery") else "custom",
             "revision": doc["revision"]} for doc in data.get(phase, [])]
    return result


if __name__ == "__main__":
    print(json.dumps(summary(json.loads(Path(sys.argv[1]).read_text()))))
