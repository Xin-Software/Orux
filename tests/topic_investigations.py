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


def investigate(root, model, name, guidance, live):
    question, reply = CASES[name]
    messages = exchanges(question, reply)
    calls = []

    def chat(body):
        turn = json.loads(next(history_item(i)["content"] for i in body["input"] if i.get("role") == "user"))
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
        if live:
            result = forward(body)
        elif not calls:
            result = completed(model, call("relate", newer="e8", older="e7", previous="none",
                                          kind="related", expectedRevision=0, evidence=["e7", "e8"],
                                          confidence=80, basis="Both address duplicate events."))
        else:
            result = completed(model, dict(content="Done"))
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
        changes = db.execute("""SELECT n.event,o.event,c.kind,r.confidence FROM relationship_changes c
            JOIN relationship_reviews r USING(item,newer,older)
            JOIN dialogue_turns n ON n.seq=c.newer JOIN dialogue_turns o ON o.seq=c.older
            JOIN discovery_items i ON i.id=c.item WHERE i.origin='e8' ORDER BY c.rowid""").fetchall()
        edges = db.execute("""SELECT o.event,l.kind FROM exchange_links l
            JOIN dialogue_turns n ON n.seq=l.newer JOIN dialogue_turns o ON o.seq=l.older
            WHERE n.event='e8' AND l.active AND l.origin='discovery' ORDER BY o.seq""").fetchall()
    report = dict(case=name, guidance=guidance, calls=calls, states=[i["state"] for i in items],
                  changes=changes, edges=edges)
    print("TRIAL", json.dumps(report), flush=True)
    if not live:
        assert edges == [("e7", "related")] and len(calls) == 2
    return bool(calls) and all(i["state"] == "done" for i in items)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--model", choices=["gpt-6-luna", "gpt-6-sol"], required=True)
    parser.add_argument("--live", action="store_true")
    parser.add_argument("--repeat", type=int, choices=[0, 1], default=0)
    args = parser.parse_args()
    trials = [(case, guided) for case in CASES for guided in (False, True)]
    if args.repeat:
        trials.reverse()
    if not args.live:
        trials = [("implicit-good", True)]
    complete = []
    for case, guided in trials:
        with tempfile.TemporaryDirectory() as folder:
            complete.append(investigate(Path(folder), args.model, case, guided, args.live))
    assert all(complete)
