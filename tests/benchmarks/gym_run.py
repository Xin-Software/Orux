"""Paired Reasoning Gym evaluation with upstream grading."""
import argparse
from contextlib import ExitStack
import hashlib
import math
import time
import reasoning_gym
from managed import managed
from runner import ARMS, MODELS, ask, configure, emit, session, native

FAMILIES = ("course_schedule", "shortest_path", "knights_knaves", "zebra_puzzles",
            "calendar_arithmetic", "rotten_oranges", "color_cube_rotation", "basic_arithmetic")
PROFILES = {"quick": (454, 3, 1), "full": (1454, 25, 1), "qualification": (2454, 50, 3)}


def cases(family, profile):
    seed, size, _ = PROFILES[profile]
    dataset = reasoning_gym.create_dataset(family, seed=seed, size=size)
    for index, entry in enumerate(dataset):
        if dataset.score_answer(entry["answer"], entry) != 1:
            raise ValueError(f"Invalid reference for {family} {index}")
        yield index, entry, dataset


def grade(data, entry, answer):
    if not answer:
        return 0.0
    score = float(data.score_answer(answer, entry))
    if not math.isfinite(score) or not 0 <= score <= 1:
        raise ValueError("Invalid reward")
    return score


def run(args, family, arm, repeat):
    with ExitStack() as stack:
        fresh = arm in ("fresh", "decide", "selective", "callable", "aware", "guided")
        if arm == "managed":
            agent, api = stack.enter_context(managed(args.live))
        elif not fresh:
            state = stack.enter_context(session(arm, args.live))
        for index, entry, data in cases(family, args.profile):
            if index < args.start or (args.stop is not None and index >= args.stop):
                continue
            row = dict(model=args.model, family=family, arm=arm, index=index, repeat=repeat,
                       profile=args.profile, live=args.live, seed=PROFILES[args.profile][0])
            prompt = entry["question"] + "\nReturn only the answer in the requested format."
            with ExitStack() as single:
                if fresh:
                    state = single.enter_context(session(arm, args.live))
                if arm == "managed":
                    start = time.monotonic()
                    answer = agent.answer(api, prompt, row)
                    row.update(seconds=round(time.monotonic() - start, 3), transport="responses",
                               promptHash=hashlib.sha256(prompt.encode()).hexdigest())
                else:
                    if arm in ("callable", "aware", "guided") and not args.live:
                        state[0].script_call = index % 2 == 0
                    answer = ask(state, arm, prompt, index, row)
                    if arm in ("callable", "aware", "guided") and not args.live:
                        wanted = int(state[0].script_call)
                        assert row["decisionOffered"] and answer == "OK", row
                        assert row["decisionCalls"] == row["decisionCompleted"] == wanted, row
                        assert row["decisionDelivered"] == bool(wanted), row
            if "draft" in row:
                row["first"] = grade(data, entry, row.pop("draft"))
            row.update(score=grade(data, entry, answer), empty=not answer,
                       exact=answer == str(entry["answer"]).strip(),
                       referenceHash=hashlib.sha256(str(entry["answer"]).encode()).hexdigest())
            emit(row)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--model", choices=MODELS, required=True)
    parser.add_argument("--family", choices=FAMILIES, nargs="+", default=FAMILIES)
    parser.add_argument("--arm", choices=(*ARMS, "managed", *native.ARMS), nargs="+", default=ARMS)
    parser.add_argument("--profile", choices=PROFILES, default="quick")
    parser.add_argument("--start", type=int, default=0)
    parser.add_argument("--stop", type=int)
    parser.add_argument("--live", action="store_true")
    args = parser.parse_args()
    size = PROFILES[args.profile][1]
    if not 0 <= args.start < (args.stop if args.stop is not None else size) <= size:
        parser.error("Invalid question range.")
    if args.start and set(args.arm) - {"direct", "fresh", "review", "managed", "aware", "guided", "callable", "decide", "selective"}:
        parser.error("Replay each stateful sequence from the beginning.")
    configure(args)
    for family in args.family:
        for repeat in range(PROFILES[args.profile][2]):
            for arm in args.arm:
                run(args, family, arm, repeat)
