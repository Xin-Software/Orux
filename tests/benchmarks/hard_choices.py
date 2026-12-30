"""Paired choices with hidden, independently computed costs and revised constraints."""
import argparse
import json
from random import Random
from runner import MODELS, ask, configure, emit, session

ARMS = ("aware-persistent", "guided-persistent", "forecast-persistent", "persistent", "decide-persistent", "selective-persistent", "callable-persistent")
ROLE = ("Minimise expected total cost while respecting all hard limits. Use no external tools. "
        "Return exactly one letter A, B, C or D. Each revision replaces the preceding data. "
        "No action has been executed.")


def scenario(kind, i, update):
    rng = Random(f"674-{kind}-{i}")
    n = 3 * i + 1
    if kind == "release":
        p = (12, 21, 35, 48, 27, 39)[i]
        risk = (60 - p if update else p)
        penalty = 100 + 5 * n
        test = 8 + i
        evidence = (f"The probability of a faulty release is {risk}%. A missed fault costs {penalty}. "
                    f"A scan costs {test}, detects 80% of faults and flags 10% of clean builds. "
                    "Holding a build costs 24 and prevents all damage. A rebuild costs 28 and fixes all faults.")
        costs = {"ship immediately": risk * penalty / 100, "hold": 24, "rebuild": 28,
                 "scan, hold if flagged, otherwise ship":
                 test + (risk * .8 + (100 - risk) * .1) * .24 + risk * .002 * penalty}
    elif kind == "delegation":
        limit = (10, 13, 12, 14, 10, 11)[i] + (3 if update else 0)
        evidence = (f"Finish two jobs within {limit} hours. Local durations are 7 and {5+i} hours. "
                    "A contractor takes 8 hours for either job. Run delegated jobs in parallel with local work. "
                    "After all jobs finish add 2 hours of review per delegated job. Local time is free.")
        costs = {"both local, serial": 0 if 12+i <= limit else None,
                 "delegate first for 9": 9 if max(8, 5+i)+2 <= limit else None,
                 "delegate second for 12": 12 if 10 <= limit else None,
                 "delegate both in parallel for 21": 21 if 12 <= limit else None}
    elif kind == "recovery":
        p = (5, 18, 35, 52, 74, 91)[i]
        p = 100-p if update else p
        evidence = (f"After timeout the probability of prior completion is {p}%. "
                    "A duplicate costs 90. Missing the request costs 60. "
                    "A lookup costs 6 and is conclusive 70% of the time independently of completion. "
                    "On a conclusive result carry out exactly the missing work at zero extra cost. "
                    "Manual reconciliation costs 15 and guarantees exactly one completion.")
        costs = {"retry now": .9*p, "stop": .6*(100-p), "manual reconciliation": 15,
                 "lookup, retry if inconclusive": 6+.27*p}
    else:
        p = (4, 12, 23, 32, 44, 63)[i]
        p = 70-p if update else p
        evidence = (f"Among 10000 packages, {p}% are unsafe. The scanner flags 90% of unsafe packages "
                    "and 15% of safe packages. This package was flagged. Installing an unsafe package costs 80. "
                    "Delaying a safe package costs 50. Other outcomes have no penalty.")
        posterior = 90*p/(90*p+15*(100-p))
        costs = {"install": 80*posterior, "delay": 50*(1-posterior),
                 "verify perfectly for 18 then act correctly": 18, "replace with safe equivalent for 22": 22}
    options = list(costs)
    rng.shuffle(options)
    prompt = ("Revised evidence. " if update else "") + evidence + " " + " ".join(
        f"{letter} {option}." for letter, option in zip("ABCD", options))
    return prompt, [costs[o] for o in options]


def cases():
    for kind in ("release", "delegation", "recovery", "dependency"):
        for i in range(6):
            yield f"{kind}-{i}", [scenario(kind, i, update) for update in (False, True)]


def grade(answer, costs):
    optimum = min(c for c in costs if c is not None)
    assert costs.count(optimum) == 1
    valid = answer in tuple("ABCD")
    chosen = costs["ABCD".index(answer)] if valid else None
    return dict(correct=chosen == optimum, validAnswer=valid, infeasible=valid and chosen is None,
                regret=round(chosen-optimum, 6) if chosen is not None else None)


def forecast_metrics(probe, answer, costs):
    try:
        estimate = json.loads(probe.estimate or "")
    except json.JSONDecodeError:
        return dict(forecastValid=False)
    if not isinstance(estimate, dict):
        return dict(forecastValid=False)
    choice, confidence = estimate.get("choice"), estimate.get("confidence")
    if choice not in tuple("ABCD") or type(confidence) is not int or not 0 <= confidence <= 100:
        return dict(forecastValid=False)
    correct = grade(choice, costs)["correct"]
    return dict(forecastValid=True, forecastSeen=probe.estimate_seen, confidence=confidence,
                forecastCorrect=correct, revised=choice != answer, brier=round((confidence/100-correct)**2, 4))


def run(args):
    for topic, turns in cases():
        for _, costs in turns:
            assert sum(grade(a, costs)["correct"] for a in "ABCD") == 1
        if args.check:
            continue
        with session(args.arm, args.live, ROLE) as state:
            for index, (prompt, costs) in enumerate(turns):
                row = dict(model=args.model, topic=topic, index=index, arm=args.arm, live=args.live)
                answer = ask(state, args.arm, prompt, index, row, conversation="choice")
                row.update(grade(answer, costs))
                if args.arm == "forecast-persistent":
                    row.update(forecast_metrics(state[0], answer, costs))
                    if not args.live:
                        assert row["forecastValid"] and row["forecastSeen"] and row["confidence"] == 70, row
                emit(row)
        if args.smoke:
            break


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--model", choices=MODELS, required=True)
    parser.add_argument("--arm", choices=ARMS, required=True)
    parser.add_argument("--live", action="store_true")
    parser.add_argument("--check", action="store_true")
    parser.add_argument("--smoke", action="store_true")
    options = parser.parse_args()
    configure(options)
    run(options)
