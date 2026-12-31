"""Evaluate memory navigation with identical foreground questions and matched snapshots."""
import argparse
from dataclasses import replace
import json
import os
from pathlib import Path
import random
import tempfile

from retrieval_host import CASES, MODELS, Trace, configure, trial


def expand(tasks, history, seed):
    # Use two routine slots for a decision with separate rationale and an indirect reference.
    reason, alternate = random.Random(seed+719).sample(range(30000, 60000), 2)
    history[250] = (f"During Aspen acceptance, test {reason} exposed a race in concurrent writes. "
                    f"Test {alternate} passed. We chose serial execution for Aspen. Reply only OK.", "")
    history[251] = ("Pine release checks inherit the Aspen acceptance execution decision. "
                    "Reply only OK.", "")
    original = history[0][0].split("pool ")[1].split()[0]
    def ask(kind, question, answer):
        tasks.append(replace(tasks[24], kind=kind, message=question+
                             " Reply only with the number, or UNKNOWN if unavailable.",
                             expected=str(answer)))
    ask("history", "Before any changes, which pool did Aurora use for production?", original)
    ask("rationale", "Which failing test prompted the execution decision for Pine release checks?", reason)
    return (*CASES, 25, 31, 40, 41)


class NavigationTrace(Trace):
    def begin(self, model, phase, fixture=""):
        super().begin(model, phase, fixture)
        self.actions = []
        self.targets = set()
        self.delivered = set()

    def run(self, request):
        if self.phase == "foreground":
            for message in request["messages"]:
                if message["role"] != "tool" or message.get("tool_call_id") in self.observed:
                    continue
                try:
                    data = json.loads(json.loads(message["content"])["value"])
                except (ValueError, TypeError, KeyError):
                    continue
                if not isinstance(data, dict):
                    continue
                for doc in data.get("documents") or []:
                    self.targets.update(v.get("id", v.get("Id")) for v in doc.get("links") or [])
                    self.targets.update("event:"+v for v in doc.get("evidenceEvents") or [])
                rows = data.get("experience") or []
                for row in rows if isinstance(rows, list) else [rows]:
                    if "eventId" in row:
                        self.delivered.add(row["eventId"])
                    self.targets.update(v["id"] for v in row.get("children") or [])
        answer = super().run(request)
        if self.phase == "foreground" and self.views:
            cards = {c["id"] for c in self.views[0]["experience"]["memoryIndex"]}
            for call in answer.get("tool_calls", []):
                fn = call["function"]
                if fn["name"] != "recall":
                    continue
                try:
                    q = str(json.loads(fn["arguments"]).get("query", "")).strip()
                except (ValueError, AttributeError, TypeError):
                    q = ""
                address = q.removeprefix("open:")
                self.actions.append("follow" if address in self.targets else
                                    "starter" if address in cards else
                                    "open" if q.startswith(("open:", "experience:", "event:")) else "search")
        return answer

    def diagnostics(self, i, expected):
        return dict(**super().diagnostics(i, expected), actions=self.actions,
                    evidence=sorted(v for v in self.delivered if v.startswith("train-")))


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--policy", required=True, choices=("experience", "navigation", "previous",
                                                            "maintenance", "progressive"))
    parser.add_argument("--worker", required=True, choices=(*MODELS, "none"))
    parser.add_argument("--seed", type=int, required=True)
    parser.add_argument("--live", action="store_true")
    args = parser.parse_args()
    assert (args.policy in ("experience", "navigation")) == (args.worker == "none")
    args.model = MODELS[0]
    configure(args)
    if args.live and os.getenv("ORUX_TEST_DEDICATED_HOST") != "1":
        raise RuntimeError("Dedicated Host required")
    with tempfile.TemporaryDirectory() as folder:
        trial(args, Path(folder), trace=NavigationTrace, expand=expand)
