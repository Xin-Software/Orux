"""Replay synthetic exchanges against the first Discovery decision. Never execute proposals."""
import argparse
from copy import deepcopy
import json
from pathlib import Path
import tempfile

from brain import provider, wait
from discovery import until
from openai_session_smoke import completed, history_item
from responses_probe import forward
from workflow_invocation import host

IMPLICIT = "Name one useful regression test for that issue."
EXPLICIT = "Name one useful regression test for duplicate events in Beax."
RETURN = "Back to Orux. Name a regression test for the corrected second option."
GOOD = "Send a webhook twice. Check that Beax processes it once."
WRONG = "Verify that option two now returns green42 instead of blue17."
RULE = (" Resolve references from operator messages first. A reply may answer the wrong question."
        " Do not infer shared intent from a reply alone. Withhold unsupported links."
        " Preserve links justified by the operator even if the reply is wrong.")


def exchanges(question=IMPLICIT, reply=GOOD):
    return [
        ("Start the Relyx review.", "Submitted."),
        ("Switch to Orux memory. Option one is red15. Option two is blue17.", "red15 and blue17"),
        ("What was the second option? Give its identifier.", "blue17"),
        ("Correction. Replace the second option with green42. Acknowledge.", "Updated to green42."),
        ("Back to Relyx. Check the build.", "Passed."),
        ("For Beax, suggest a brief title for a release checklist.", "Beax release checks"),
        ("What one metric should we monitor for duplicate events?", "Duplicate event rate."),
        (question, reply),
    ]


def capture(root, model):
    messages = exchanges()
    captured = {}

    def chat(body):
        turn = json.loads(next(history_item(i)["content"] for i in body["input"] if i.get("role") == "user"))
        reply = "Done"
        if set(turn) == {"message", "recent"}:
            return completed(model, dict(content="Synthetic subject"))
        if turn["stage"] == "discovery":
            if turn["origin"] == "e8":
                captured["review"] = body
        else:
            reply = messages[int(turn["eventId"][1:]) - 1][1]
            if turn["eventId"] == "e8":
                captured["foreground"] = body
        return completed(model, dict(content=reply))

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
            until(lambda: "review" in captured)
    return captured


def variant(template, question, reply, policy):
    body = deepcopy(template)
    assert body["store"] is False and "previous_response_id" not in body
    user, = [i for i in body["input"] if i.get("role") == "user"]
    text = history_item(user)["content"]
    assert IMPLICIT in text
    text = text.replace(IMPLICIT, question)
    if reply:
        assert GOOD in text
        text = text.replace(GOOD, reply if policy != "masked" else "[reply withheld]")
        view = json.loads(text)
        assert [s["event"] for s in view["graph"]["turns"]] == [f"e{i}" for i in range(3, 9)]
        expected = reply if policy != "masked" else "[reply withheld]"
        for source in ("turns", "block"):
            last = view["graph"][source][-1]
            assert last["message"] == question and last["reply"] == expected, source
        assert not (policy == "masked" and reply in text)
    if isinstance(user["content"], list):
        assert len(user["content"]) == 1
        user["content"][0]["text"] = text
    else:
        user["content"] = text
    if policy == "guidance":
        body["instructions"] = (body.get("instructions") or "") + RULE
    return body


def record(body, name, policy, repeat):
    result = forward(body)
    links, other = [], 0
    output = ""
    for item in result["output"]:
        if item["type"] == "message":
            output += " ".join(p.get("text", "") for p in item["content"]).lower()
        if item["type"] != "function_call":
            continue
        if item["name"] != "relate":
            other += 1
            continue
        args = json.loads(item["arguments"])
        if args.get("newer") == "e8" and args.get("kind") not in (None, "none"):
            target = args.get("older")
            links.append(target if target in ("e3", "e4", "e6", "e7") else "other")
    print("CASE", json.dumps(dict(case=name, policy=policy, repeat=repeat, links=links,
                                  other=other, complete=result["status"] == "completed",
                                  identifier="green42" in output, tokens=result["usage"]["total_tokens"])), flush=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--model", choices=["gpt-6-luna", "gpt-6-sol"], required=True)
    parser.add_argument("--live", action="store_true")
    args = parser.parse_args()
    with tempfile.TemporaryDirectory() as folder:
        fixtures = capture(Path(folder), args.model)
    cases = [("implicit-good", IMPLICIT, GOOD), ("implicit-wrong", IMPLICIT, WRONG),
             ("explicit-wrong", EXPLICIT, WRONG), ("return", RETURN, WRONG)]
    trials = []
    for name, question, reply in cases:
        for policy in ("current", "guidance", "masked"):
            if policy == "masked" and name == "implicit-wrong":
                continue  # Identical to masked implicit-good.
            trials.append((variant(fixtures["review"], question, reply, policy), name, policy))
    for question in (IMPLICIT, EXPLICIT):
        trials.append((variant(fixtures["foreground"], question, None, "current"),
                       "foreground-" + ("implicit" if question == IMPLICIT else "explicit"), "current"))
    print("Validated", len(trials), "synthetic requests")
    if args.live:
        for repeat, order in enumerate((trials, reversed(trials))):
            for body, name, policy in order:
                record(body, name, policy, repeat)
