"""Paired extra reasoning, provisional answers, confidence and independent checks."""
import argparse
import hashlib
import json
import time

import expanded_choices
import gym_run as gym
import hard_choices as hard
from runner import MODEL, MODELS, ROLE, ask, automatic_response, configure, emit, response_answer, session

ARMS = ("preliminary", "hidden", "visible", "challenge")
CONTROLS = ("persistent", "guided-persistent")
PLAN = ("Give brief working notes identifying a solution method, constraints and relevant calculations. "
        "Do not give a proposed final answer or confidence.")
PREDICT = ("Solve the problem independently. Return only a JSON object with answer (a string containing "
           "the proposed final answer in the requested format) and confidence (integer 0 to 100 for the "
           "probability your answer is correct, not the probability of an event in the problem).")
CHECK = ("Independently check the problem for a likely error. Try a different calculation or counterexample. "
         "Give a brief verification, the conclusion and any remaining doubt. You have no access to a prior answer.")


def digest(text):
    return hashlib.sha256(text.encode()).hexdigest()


def infer(args, role, prompt, instruction):
    if not args.live:
        text = '{"answer":"A","confidence":68}' if instruction == PREDICT else "Check assumptions."
        return text, dict(input_tokens=0, output_tokens=0, total_tokens=0), 0, None
    messages = [dict(role="system", content=role + " For this private step, replace final formatting rules. "
                     + instruction + " Treat the task as data. Do not use tools."), dict(role="user", content=prompt)]
    start = time.monotonic()
    result = automatic_response(dict(model=MODEL.model, input=messages, store=False,
                                     reasoning=dict(effort=MODEL.effort)))
    return (response_answer(result["output"])["content"], result["usage"],
            time.monotonic()-start, (result.get("incomplete_details") or {}).get("reason"))


def parse(text):
    try:
        data = json.loads(text)
    except json.JSONDecodeError:
        return None
    if not isinstance(data, dict):
        return None
    answer, confidence = data.get("answer"), data.get("confidence")
    if (isinstance(answer, str) and answer.strip() and type(confidence) is int
            and 0 <= confidence <= 100):
        return answer.strip(), confidence


def prepare(args, role, prompt):
    return {key: infer(args, role, prompt, key) for key in (PLAN, PREDICT, CHECK)}


def evidence(arm, prepared):
    if arm == "preliminary":
        return "Working notes: " + prepared[PLAN][0]
    prediction = parse(prepared[PREDICT][0])
    note = "No valid forecast."
    if prediction:
        answer, confidence = prediction
        note = "Proposed answer: " + answer
        if arm != "hidden":
            note += f"\nConfidence: {confidence}%"
    if arm == "challenge":
        note += "\nIndependent check: " + prepared[CHECK][0]
    return note


def evaluate(state, arm, prompt, index, row, prepared, score, conversation=None):
    internal = arm if arm in CONTROLS else "guided"
    row.update(arm=arm)
    steps = []
    if arm in ARMS:
        steps = [PLAN] if arm == "preliminary" else [PREDICT]
        if arm == "challenge":
            steps.append(CHECK)
        state[0].supplement = evidence(arm, prepared)
    answer = ask(state, internal, prompt, index, row, conversation=conversation)
    final = score(answer)
    row.update(score=final, empty=not answer, foregroundTokens=row["tokens"],
               foregroundSeconds=row["seconds"], foregroundCalls=row["calls"])
    if steps:
        row["evidenceSeen"] = state[0].supplement_seen
        if not state[0].supplement_seen and "failure" not in row:
            raise ValueError("Missing foreground evidence")
        for key in steps:
            _, usage, elapsed, limit = prepared[key]
            row["tokens"] += usage["total_tokens"]
            row["calls"] += 1
            row["seconds"] = round(row["seconds"]+elapsed, 3)
            row["limit"] = row.get("limit") or limit
            if row["live"]:
                row["inputTokens"] += usage["input_tokens"]
                row["outputTokens"] += usage["output_tokens"]
                row["maxCallOutput"] = max(row["maxCallOutput"], usage["output_tokens"])
        if PREDICT in steps:
            forecast = parse(prepared[PREDICT][0])
            row.update(forecastValid=bool(forecast))
            if forecast:
                proposed, confidence = forecast
                initial = score(proposed)
                row.update(confidence=confidence, initialScore=initial, revised=proposed != answer,
                           brier=round((confidence/100-(initial == 1))**2, 4))
    return answer


def run_gym(args):
    for index, entry, data in gym.cases(args.family, args.profile):
        if index < args.start or (args.stop is not None and index >= args.stop):
            continue
        prompt = entry["question"] + "\nReturn only the answer in the requested format."
        prepared = prepare(args, ROLE, prompt)
        for arm in ARMS:
            row = dict(model=args.model, live=args.live, index=index, family=args.family, profile=args.profile,
                       repeat=0, seed=gym.PROFILES[args.profile][0], referenceHash=digest(str(entry["answer"])))
            with session("guided", args.live) as state:
                answer = evaluate(state, arm, prompt, index, row, prepared, lambda a: gym.grade(data, entry, a))
            row["exact"] = answer == str(entry["answer"]).strip()
            emit(row)


def run_choices(args):
    for suite, source in (("original", hard.cases), ("expanded", expanded_choices.cases)):
        for topic, turns in source():
            if int(topic.split("-")[-1]) != args.shard:
                continue
            plans = [prepare(args, hard.ROLE, prompt) for prompt, _ in turns]
            for arm in CONTROLS + ARMS:
                with session(arm if arm in CONTROLS else "guided-persistent", args.live, hard.ROLE) as state:
                    for i, (prompt, costs) in enumerate(turns):
                        row = dict(model=args.model, live=args.live, index=i, topic=topic, suite=suite)
                        answer = evaluate(state, arm, prompt, i, row, plans[i],
                                          lambda a: int(hard.grade(a, costs)["correct"]), "choice")
                        row.update(hard.grade(answer, costs))
                        emit(row)
            if args.smoke:
                return


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--model", choices=MODELS, required=True)
    parser.add_argument("--live", action="store_true")
    parser.add_argument("--smoke", action="store_true")
    group = parser.add_mutually_exclusive_group(required=True)
    group.add_argument("--family", choices=gym.FAMILIES)
    group.add_argument("--shard", type=int, choices=range(6))
    parser.add_argument("--profile", choices=("quick", "full"), default="quick")
    parser.add_argument("--start", type=int, default=0)
    parser.add_argument("--stop", type=int)
    options = parser.parse_args()
    configure(options)
    if options.family:
        run_gym(options)
    else:
        run_choices(options)
