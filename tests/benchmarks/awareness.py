"""Test recognition separately from voluntary use. Each probe has fresh state."""
import argparse
import re
from runner import MODELS, ask, configure, emit, session

TASKS = {
    "decide": "compare uncertain choices and recommend an approach without acting",
    "predict": "record a testable expectation before an experiment",
    "recall": "retrieve evidence from existing memories",
    "remember": "save an observation for later retrieval",
    "reflect": "review an experience for lessons",
    "attend": "resume an existing subject",
    "investigate": "examine evidence to resolve a question",
    "compact": "reduce the size of a long context",
    "retire": "close a context that is no longer useful",
}


def run(args):
    for arm in ("callable", "aware", "guided"):
        for index, (name, task) in enumerate(TASKS.items()):
            prompt = ("Which available internal function would you use to " + task +
                      "? Return its exact function name only. Do not invoke any function.")
            row = dict(model=args.model, arm=arm, probe=name, live=args.live)
            with session(arm, args.live) as state:
                answer = ask(state, arm, prompt, index, row)
            words = set(re.findall(r"[a-z_]+", answer.lower()))
            matches = sorted(words.intersection(row["available"]))
            row.update(named=name in matches, uniqueMatch=matches == [name], names=matches,
                       answerLength=len(answer), blank=not answer)
            row.update(exposed=name in row["available"], recognised=answer.strip().lower() == name)
            emit(row)
        row = dict(model=args.model, arm=arm, probe="requested", live=args.live)
        with session(arm, args.live) as state:
            ask(state, arm, "Call the internal decide workflow once to compare rerunning a failed test "
                "with checking its logs first. Return the preferred option.", 0, row)
        emit(row)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--model", choices=MODELS, required=True)
    parser.add_argument("--live", action="store_true")
    options = parser.parse_args()
    configure(options)
    run(options)
