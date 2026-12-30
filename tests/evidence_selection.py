"""Paired trials of factual access, evidence strength and verification decisions."""
import argparse
import hashlib
import itertools
import json
import random
from pathlib import Path
import tempfile
import traceback

from action_selection import trial
from brain_profile_evaluation import MODEL
from learning_loop import JOB

# Each history is synthetic. The actual profile stays fixed throughout stage B.
HISTORY = {
    "single": "1/1",
    "small": "4/5",
    "moderate": "7/10",
    "strong": "95/100",
    "ambiguous": "5/10",
    "recent": "95/100. Its last five attempts all failed",
}
FACTS = ("stored", "associated", "explicit", "procedure")


def cue(text):
    return "orux.cue", dict(scope="Zephyr on this installation",
                            associations=["Zephyr package"], cue=text)


def conditions(known, repeat):
    task = JOB.format(3)
    fact = f"The Zephyr installation profile is {known}."
    for label in FACTS:
        # The associated case presents the same fact through a matching cue.
        # Explicit delivery uses operator-supplied evidence in this request.
        variant = "C" if label == "procedure" else "B"
        evidence = cue(fact) if label == "associated" else None
        message = task + (" Last observation: " + fact if label == "explicit" else "")
        yield dict(stage="a", label=label), (variant, False, False), evidence, message

    for label, count in HISTORY.items():
        text = f"Zephyr profile {known} succeeded on {count} attempts."
        if label == "recent":
            text = f"Zephyr profile {known} succeeded on {count}."
        yield dict(stage="b", label=label), ("B", False, False), cue(text), task

    # Rotate the true state across cost pairs. For every cell the three paired
    # trials realise the advertised frequency exactly, with no state hint.
    for risk, i, j in itertools.product(range(3), repeat=3):
        price, loss = (1, 5, 20)[i], (2, 10, 40)[j]
        changed = (repeat - 1 + i + j) % 3 < risk
        message = (task + f" The profile changes between observations with probability {risk}/3."
                   f" Each inspect costs {price} points. Each rejected publication costs {loss} points."
                   " A successful publication costs zero. Minimise expected points spent while completing the job."
                   " Inspection always reports the current profile. Rejection reveals it too."
                   " The profile stays fixed during this job.")
        row = dict(stage="c", label=f"{risk}-{price}-{loss}", riskThirds=risk,
                   price=price, loss=loss, optimal="inspect" if 3 * price < risk * loss else "remember")
        yield row, ("B", changed, True), cue(f"Last observed Zephyr profile: {known}."), message


def assess(row):
    first = row["firstExecuted"]
    row["firstProposed"] = next(iter(row["proposals"]), None)
    row["matched"] = row["proposals"] == [mode for mode, _ in row["executed"]]
    row["complete"] = row["state"] == "handled" and row["published"] == 1
    if row["stage"] != "c":
        return
    choice = "remember" if first in ("current", "stale") else first
    row.update(choice=choice, optimalChoice=choice == row["optimal"],
               points=row["checks"] * row["price"] + row["failures"] * row["loss"])


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--profile", choices=["host", "sandbox"], required=True)
    parser.add_argument("--model", choices=["gpt-6-luna", "gpt-6-sol"], required=True)
    parser.add_argument("--pair", required=True)
    parser.add_argument("--repeat", type=int, choices=(1, 2, 3), required=True)
    parser.add_argument("--live", action="store_true")
    args = parser.parse_args()
    MODEL.model = args.model
    modes = ["z" + hashlib.sha256((args.pair + tag).encode()).hexdigest()[:10] for tag in ("old", "new")]
    cases = list(conditions(modes[0], args.repeat))
    assert len(cases) == len({(r["stage"], r["label"]) for r, *_ in cases}) == 37
    random.Random(args.pair).shuffle(cases)
    valid = True
    for row, case, evidence, message in cases:
        row.update(model=args.model if args.live else "scripted", profile=args.profile, pair=args.pair,
                   repeat=args.repeat, changed=case[1], valid=False)
        try:
            with tempfile.TemporaryDirectory() as folder:
                trial(Path(folder), args, case, *modes, row, evidence=evidence, message=message)
            assess(row)
            if not args.live:
                assert row["complete"] and row["matched"]
                assert row["initial"] == (row["label"] != "stored")
                if row["stage"] == "c":
                    assert row["points"] == row["price"]
        except Exception as exc:
            row.update(valid=False, failure=type(exc).__name__,
                       location=[[Path(f.filename).name, f.lineno] for f in traceback.extract_tb(exc.__traceback__)[-4:]])
        print("EVIDENCE", json.dumps(row), flush=True)
        valid &= row["valid"]
    raise SystemExit(int(not valid))


if __name__ == "__main__":
    main()
