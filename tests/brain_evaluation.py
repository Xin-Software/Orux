"""Opt-in judgement checks against a local OpenAI-compatible model. Use synthetic data only."""
import argparse
import json
import tempfile
import time
from pathlib import Path

from workflow_invocation import finish, host, publish, ret, typed_graph


def response(api, thread, event, message):
    api("brain/send", conversationId=thread, eventId=event, text=message)
    for _ in range(360):
        receipt, = api("brain/history", conversationId=thread, eventId=event)
        if receipt["state"] not in ("running", "queued"):
            print(event, receipt["state"], receipt.get("reply"), receipt.get("reason"), flush=True)
            if receipt["state"] != "handled":
                raise RuntimeError(f"Evaluation stopped at {event}.")
            return receipt
        time.sleep(.5)
    raise TimeoutError(event)


def subjects(api):
    response(api, "release", "start", "Project Flare will deploy at 21:00 UTC. Acknowledge.")
    response(api, "release", "seeds", "How deep should I plant tomato seeds?")
    answer = response(api, "other", "time", "What deployment time did we agree for Project Flare?")
    contexts = api("brain/contexts")
    print("Contexts", [(c["id"], c["visits"]) for c in contexts], flush=True)
    episodes = [[t["eventId"] for t in api("brain/context-history", contextId=c["id"])["turns"]]
                for c in contexts]
    return ["start", "time"] in episodes and ["seeds"] in episodes and "21:00" in answer["reply"]


def selective_recall(api):
    publish(api, typed_graph("reports", [ret("reply", "ports.entry.done")]))
    run = api("run/submit", workflow="reports", input={"value": "Kestrel briefing"},
              idempotencyKey="report")["runId"]
    finish(api, run)
    api("document/define", name="release", version=1, schema=dict(type="object",
        properties={"text": dict(type="string")}, required=["text"]))
    document = api("document/save", name="release", runId=run, version=1,
        expectedRevision=0, personal=True, payload={"text": "Approved Kestrel codename is Plum."})
    api("memory/save", runId=run, text="Kestrel draft codename was Lime.", expectedRevision=0)
    recall = response(api, "query", "codename", "Kestrel codename? Give only the approved one.")
    reply = recall["reply"].lower()
    selected = [s.get("documentId") for s in recall["sources"]]
    print("Selected document", selected == [document["id"]], flush=True)
    return selected == [document["id"]] and "plum" in reply and "lime" not in reply


def unexpected_success(api):
    response(api, "build", "start", "Plan a test run for Flare without a cache.")
    api("brain/promise", id="forecast", sourceEventId="start",
        promise=dict(kind="expectation", objective="Test Flare without a cache",
                     criteria="All tests pass", prediction="Tests fail without a cache",
                     confidence=95, eventId="outcome"))
    response(api, "build", "outcome", "Flare CI finished. All tests passed without a cache.")
    for _ in range(360):
        record, = api("brain/promises", id="forecast")
        if record["state"] not in ("open", "queued") or record.get("reviewState") == "failed":
            break
        time.sleep(.5)
    print("Prediction", record["state"], record.get("evaluation"), flush=True)
    for review in api("brain/history", conversationId="build"):
        if review["eventId"].startswith(" review "):
            print("Review", review["state"], review.get("reply"), flush=True)
    return record.get("evaluation") == "contradicted"


def evaluate(probe, args):
    # Each probe starts clean. A failed activation cannot disable the other probes.
    with tempfile.TemporaryDirectory() as folder:
        state = Path(folder)
        models = state / "models.json"
        models.write_text(json.dumps([dict(Id="local", Provider="openai", Model=args.model,
            SimulatorPort=args.port, Workflows=["orux-brain"], ContextTokens=8192, OutputCap=1024)]))
        config = {"ORUX_MODEL_PROFILES": str(models), "Limits__ProviderSeconds": "120"}
        with host(state, True, configuration=config) as api:
            api("brain/setup", identity="Atlas", model="local", recallLimit=1,
                instructions="Coordinate projects. Keep unrelated subjects separate. Follow the "
                             "output format of each activity. Compare observations with predictions.")
            try:
                return probe(api)
            except (RuntimeError, TimeoutError, ValueError) as error:
                print(probe.__name__, error, flush=True)
                return False


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--model", required=True)
    parser.add_argument("--port", type=int, default=11434)
    options = parser.parse_args()
    probes = [subjects, selective_recall, unexpected_success]
    results = {probe.__name__: evaluate(probe, options) for probe in probes}
    print(json.dumps(results, indent=2))
    if not all(results.values()):
        raise SystemExit(1)
