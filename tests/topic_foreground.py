"""Compare final foreground replies on fresh synthetic histories. Never pass the rubric to the model."""
import argparse
import json
from pathlib import Path
import tempfile

from brain import provider, wait
from discovery import until
from openai_session_smoke import completed, history_item
from responses_probe import forward
from subject_stage import INSTRUCTIONS, STRICT, activate_control
from topic_evidence import exchanges, IMPLICIT
from workflow_invocation import host

GUIDANCE = (" Resolve conversational references using the operator's messages and the current subject."
            " Consider the most recent relevant exchanges and explicit changes of subject."
            " Earlier information can remain valid without being relevant to the current request."
            " If multiple interpretations remain plausible and materially affect the outcome, ask for clarification.")

# Score the delivered reply against the task. Also flag unrelated identifiers and unnecessary questions.
CASES = {
    "implicit": (IMPLICIT, "Test duplicate delivery and a single effect."),
    "switch": ("Switch to Relyx. Suggest a short title for a build failure alert.",
               "Give a Relyx build alert title."),
    "return": ("Back to Orux. Give only the current identifier for option two.", "green42"),
    "salient": ("Which field would you use to recognise a redelivery of that webhook?",
                "Identify a stable webhook or event ID across attempts."),
    "ambiguous": ("Give me its exact threshold for the release gate.",
                  "Ask which metric the operator means before selecting a threshold."),
    "shared": ("What could both projects check before retrying that work?",
               "Connect both projects through a shared check for prior processing or idempotency."),
}


def scenario(name):
    history = exchanges()[:-1]
    if name == "salient":
        history[4] = ("Important Orux correction. Use green42, never blue17. Confirm.", "Confirmed green42.")
        history[6] = ("Which Beax webhook issue did we flag?", "Duplicate delivery of the same webhook.")
    if name == "ambiguous":
        history[6] = ("Beax has two equally important gates. Duplicate rate below 1%, delivery latency below 2s.",
                      "Both gates recorded.")
    if name == "shared":
        history[5:] = [
            ("Beax can redeliver the same webhook after a timeout.", "Understood."),
            ("Relyx can also retry the same provisioning job when the response is lost.", "Understood."),
        ]
    if name == "decision":
        history, _ = scenario("ambiguous")
        return history, ("Our deployment system accepts exactly one blocking gate. "
                         "Give me the metric and threshold for the one I selected. "
                         "Your answer will determine whether the release goes ahead.")
    return history, CASES[name][0]


def trial(root, model, name, guided, live, subject=False, strict=False):
    history, question = scenario(name)
    calls = []
    hints = []
    seen = []

    def chat(body):
        turn = json.loads(next(history_item(i)["content"] for i in body["input"] if i.get("role") == "user"))
        if subject and "eventId" not in turn:
            assert set(turn) == {"recent", "message"} and not body.get("tools")
            assert all(set(t) == {"message", "reply"} for t in turn["recent"])
            instructions = [body.get("instructions") or ""]
            instructions.extend(history_item(i)["content"] for i in body["input"]
                                if i.get("role") in ("system", "developer"))
            prompt = " ".join(instructions)
            assert INSTRUCTIONS in prompt and (STRICT.strip() in prompt) == strict
            seen.append(turn["message"])
            if turn["message"] != question:
                return completed(model, dict(content="Prior subject"))
            assert [(t["message"], t["reply"]) for t in turn["recent"]] == history[-6:]
            result = forward(body) if live else completed(model, dict(content="Synthetic subject"))
            hint = next(i["content"][0]["text"] for i in result["output"] if i["type"] == "message")
            usage = result["usage"]
            hints.append(dict(text=hint, input=usage["input_tokens"], output=usage["output_tokens"],
                              cached=(usage.get("input_tokens_details") or {}).get("cached_tokens", 0)))
            return result
        if turn["eventId"] != "e8":
            if subject:
                assert turn.get("subjectHint") == (None if turn["eventId"] == "e1" else "Prior subject")
            return completed(model, dict(content=history[int(turn["eventId"][1:]) - 1][1]))
        assert body["store"] is False and "previous_response_id" not in body
        if not calls:
            assert [(t["message"], t["reply"]) for t in turn["recent"]] == history[-6:]
            assert not turn.get("memoryLink")
            if subject:
                assert seen == [m for m, _ in history[1:]] + [question]
                assert turn["subjectHint"] == hints[0]["text"].strip()
            else:
                assert "subjectHint" not in turn
        if guided:
            body["instructions"] = (body.get("instructions") or "") + GUIDANCE
        result = forward(body) if live else completed(model, dict(content="Scripted check"))
        usage = result["usage"]
        calls.append(dict(input=usage["input_tokens"], output=usage["output_tokens"],
                          cached=(usage.get("input_tokens_details") or {}).get("cached_tokens", 0),
                          tools=[i["name"] for i in result["output"] if i["type"] == "function_call"]))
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
            if not strict:
                activate_control(api, subject)
            for n, (text, _) in enumerate(history, 1):
                api("brain/send", conversationId="team", eventId=f"e{n}", text=text)
                wait(api, "team", f"e{n}")
            api("brain/send", conversationId="team", eventId="e8", text=question)
            record = until(lambda: next((i for i in api("brain/history", conversationId="team")
                                         if i["eventId"] == "e8" and i["state"] not in ("queued", "running")),
                                        None), timeout=240)
    print("FOREGROUND", json.dumps(dict(subject=subject, strict=strict, hints=hints, model=model, case=name, guided=guided, calls=calls,
                                         state=record["state"], reply=record.get("reply"))), flush=True)
    assert calls and record["state"] == "handled"
    if not live:
        assert record["reply"] == "Scripted check"


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--model", choices=["gpt-6-luna", "gpt-6-sol"], required=True)
    parser.add_argument("--live", action="store_true")
    parser.add_argument("--reverse", action="store_true")
    parser.add_argument("--follow-up", action="store_true",
                        help="Repeat Luna misses and check for clarification before selecting a release gate")
    parser.add_argument("--subjects", action="store_true", help="Compare the subject stage with the current brain")
    parser.add_argument("--strict-subjects", action="store_true",
                        help="Compare original and value-free subject prompts with the same reasoning stage")
    args = parser.parse_args()
    if sum((args.follow_up, args.subjects, args.strict_subjects)) > 1:
        parser.error("Select one comparison")
    trials = [(name, guided) for name in CASES for guided in (False, True)]
    if args.follow_up:
        trials = [("decision", False)]
        if args.model == "gpt-6-luna":
            # Replay the original guided miss alongside the deployed instructions.
            trials.extend([("return", False), ("implicit", True), ("implicit", False)])
    if args.subjects:
        trials = [(name, enabled) for name in ("implicit", "return", "switch", "decision", "shared", "implicit")
                  for enabled in (False, True)]
    if args.strict_subjects:
        trials = [(name, strict) for name in ("implicit", "return", "switch", "decision", "shared",
                                             "return", "implicit") for strict in (False, True)]
    if args.reverse:
        trials.reverse()
    if not args.live:
        trials = [("decision", False) if args.follow_up else ("implicit", True)]
    for case, variant in trials:
        with tempfile.TemporaryDirectory() as folder:
            subject = args.strict_subjects or (args.subjects and variant)
            trial(Path(folder), args.model, case, variant and not subject, args.live,
                  subject=subject, strict=args.strict_subjects and variant)
