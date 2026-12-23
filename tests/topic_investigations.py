"""Compare settled Discovery investigations on isolated synthetic conversations."""
import argparse
import json
from pathlib import Path
import sqlite3
import tempfile
import time

from brain import provider, wait
from callable_brain import call
from discovery import until
from openai_session_smoke import completed, history_item
from responses_probe import forward
from topic_evidence import exchanges, EXPLICIT, GOOD, IMPLICIT, RETURN, RULE, WRONG
from workflow_invocation import host, state_directory


CASES = {"implicit-good": (IMPLICIT, GOOD), "implicit-wrong": (IMPLICIT, WRONG),
         "explicit-wrong": (EXPLICIT, WRONG), "return": (RETURN, WRONG)}


def settled(api):
    items = [i for i in api("brain/discovery")["items"] if i["origin"] == "e8"]
    if items and all(i["state"] in ("done", "failed", "uncertain", "discarded", "expired")
                     or (i["state"] == "pending" and i["due"] > time.time() + 2) for i in items):
        return items


def decoded(value):
    try:
        return json.loads(value)
    except (TypeError, ValueError):
        return value


def capture_results(inputs, trace):
    # Responses sends earlier outputs again. Match by call ID, never by position.
    for item in inputs:
        if item["type"] != "function_call_output" or item["call_id"] not in trace:
            continue
        entry = trace[item["call_id"]]
        envelope = decoded(item["output"])
        value = envelope.get("value", envelope) if isinstance(envelope, dict) else envelope
        entry["result"] = decoded(value)


def scripted(model, step):
    if step >= 4:
        return completed(model, dict(content="Done"))
    proposal = call("relate", newer="e8", older="e7", previous="none", kind="related",
                    expectedRevision=0, evidence=["missing"] if step == 0 else ["e7", "e8"],
                    confidence=90 if step == 3 else 80, basis="Both address duplicate events.")
    proposal["tool_calls"][0]["id"] += str(step)
    return completed(model, proposal)


def investigate(root, model, name, guidance, live):
    question, reply = CASES[name]
    messages = exchanges(question, reply)
    calls = []
    trace = {}

    def chat(body):
        turn = json.loads(next(history_item(i)["content"] for i in body["input"] if i.get("role") == "user"))
        if set(turn) == {"message", "recent"}:
            return completed(model, dict(content="Synthetic subject"))
        if turn["stage"] != "discovery":
            return completed(model, dict(content=messages[int(turn["eventId"][1:]) - 1][1]))
        if turn["origin"] != "e8":
            return completed(model, dict(content="Done"))
        assert body["store"] is False and "previous_response_id" not in body
        if not calls:
            for source in ("turns", "block"):
                last = turn["graph"][source][-1]
                assert last["message"] == question and last["reply"] == reply
        if guidance:
            body["instructions"] = (body.get("instructions") or "") + RULE
        capture_results(body["input"], trace)
        result = forward(body) if live else scripted(model, len(calls))
        for item in result["output"]:
            if item["type"] == "function_call" and item["name"] == "relate":
                key = item["call_id"]
                assert key not in trace, key
                trace[key] = dict(turn=len(calls) + 1, request=decoded(item["arguments"]), result=None)
        proposals = [i["name"] for i in result["output"] if i["type"] == "function_call"]
        calls.append(dict(tokens=result["usage"]["total_tokens"], relate=proposals.count("relate"),
                          other=len(proposals) - proposals.count("relate")))
        return result

    with provider(root, chat=chat, window=32768) as (config, _):
        path = Path(config["ORUX_MODEL_PROFILES"])
        profile, = json.loads(path.read_text())
        profile.update(Model=model, ChatSimulator=False, ReasoningEffort="low", OutputCap=768,
                       ContextTokens=32768, Sections=dict(preferredPercent=25))
        path.write_text(json.dumps([profile]))
        with host(root, True, configuration=config) as api:
            api("brain/setup", identity="Engineer", instructions="You are a developer for Xin. Reply briefly.",
                model="check", historyLimit=6)
            api("brain/discovery-install", intake="automatic", hourly=96)
            for n, (text, _) in enumerate(messages, 1):
                event = f"e{n}"
                api("brain/send", conversationId="team", eventId=event, text=text)
                wait(api, "team", event)
            api("brain/discovery-control", action="resume")
            items = until(lambda: settled(api), timeout=300)
            api("brain/discovery-control", action="pause")

    with sqlite3.connect(f"file:{state_directory(root)}/orux.db?mode=ro", uri=True) as db:
        changes = db.execute("""SELECT n.event,o.event,c.kind,r.confidence,r.revision FROM relationship_changes c
            JOIN relationship_reviews r USING(item,newer,older)
            JOIN dialogue_turns n ON n.seq=c.newer JOIN dialogue_turns o ON o.seq=c.older
            JOIN discovery_items i ON i.id=c.item WHERE i.origin='e8' ORDER BY c.rowid""").fetchall()
        edges = db.execute("""SELECT o.event,l.kind FROM exchange_links l
            JOIN dialogue_turns n ON n.seq=l.newer JOIN dialogue_turns o ON o.seq=l.older
            WHERE n.event='e8' AND l.active AND l.origin='discovery' ORDER BY o.seq""").fetchall()
    for entry in trace.values():
        request = entry["request"]
        if isinstance(request, dict):
            pair = (request.get("newer"), request.get("older"))
            entry["finalPairRevision"] = next((row[4] for row in changes if row[:2] == pair), None)
    report = dict(relateTrace=trace, case=name, guidance=guidance, calls=calls, states=[i["state"] for i in items],
                  changes=changes, edges=edges)
    print("TRIAL", json.dumps(report), flush=True)
    results = [entry["result"] for entry in trace.values()]
    assert all(result is not None for result in results), trace
    if not live:
        assert edges == [("e7", "related")] and changes == [("e8", "e7", "related", 80, 1)]
        assert results[0]["error"] == "invalid_relationship_evidence"
        assert results[1]["replay"] is False and results[2]["replay"] is True
        assert results[1]["revision"] == results[2]["revision"] == 1
        assert results[3]["error"] == "relationship_conflict"
    return bool(calls) and all(i["state"] == "done" for i in items)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--model", choices=["gpt-6-luna", "gpt-6-sol"], required=True)
    parser.add_argument("--live", action="store_true")
    parser.add_argument("--repeat", type=int, choices=[0, 1], default=0)
    parser.add_argument("--guided-case", choices=CASES, help="Run one guided live case")
    args = parser.parse_args()
    trials = [(case, guided) for case in CASES for guided in (False, True)]
    if args.guided_case:
        trials = [(args.guided_case, True)]
    if args.repeat:
        trials.reverse()
    if not args.live:
        trials = [("implicit-good", True)]
    complete = []
    for case, guided in trials:
        with tempfile.TemporaryDirectory() as folder:
            complete.append(investigate(Path(folder), args.model, case, guided, args.live))
    assert all(complete)
