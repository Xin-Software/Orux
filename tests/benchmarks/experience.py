"""Compare matched cold sessions, supplied history and native persistence."""
import argparse
from collections import defaultdict
from dataclasses import replace
from hashlib import sha256
import json
import os
from pathlib import Path
import tempfile
import time

from continuous import SEEDS, tasks, forecast
from managed import managed
from runner import MODELS, Relay, ask, configure, drain, emit, service, session

ROLE = ("Choose the best option using available evidence. Return only one letter A, B, C or D. "
        "For outcome notices acknowledge with OK. No external actions.")
ARMS = ("managed", "informed", "fresh", "passive", "none", "prediction", "foreground",
        "both", "native", "readback", "discovery")
STORED = ("native", "readback", "discovery")
FORECAST = ("none", "prediction", "foreground", "both")


def sequence(seed):
    # Counterbalance answer letters across two seeds and both queues, before and after remapping.
    for t in tasks(seed):
        if t.family in ("stable", "shift"):
            lane = (seed+t.step) % 2
            offset = 2 * (SEEDS.index(seed) ^ int(t.family == "shift" and t.step < 8))
            t = replace(t, key="ABCD"[offset+lane])
        yield t


def exposure(past):
    return ("Prior observations (oldest first): " + json.dumps(past[-6:])) if past else ""


def append(prompt, note):
    return prompt + "\n" + note if note else prompt


def record(args, trial, i):
    return dict(model=args.model, live=args.live, arm=args.arm, seed=args.seed, index=i,
                step=trial.step, family=trial.family, taskHash=sha256(trial.text.encode()).hexdigest())


def complete(row, answer, trial):
    row.update(correct=answer == trial.key, valid=answer in tuple("ABCD"),
               totalTokens=row["tokens"] + row.get("feedbackTokens", 0) + row.get("forecastTokens", 0),
               totalCalls=row["calls"] + row.get("feedbackCalls", 0) + int("forecastTokens" in row),
               totalSeconds=round(row["seconds"]+row.get("feedbackSeconds", 0)+row.get("forecastSeconds", 0), 3))
    emit(row)


def controls(args, trials):
    if args.arm == "fresh":
        for i, t in enumerate(trials):
            row = record(args, t, i)
            with session("fresh", args.live, ROLE) as state:
                answer = ask(state, "fresh", t.text, i, row)
            complete(row, answer, t)
        return
    past = defaultdict(list)
    with managed(args.live, role=ROLE) as (agent, api):
        for i, t in enumerate(trials):
            row = record(args, t, i)
            evidence = exposure(past[t.family]) if args.arm == "informed" else ""
            start = time.monotonic()
            answer = agent.answer(api, append(t.text, evidence), row)
            row.update(seconds=round(time.monotonic()-start, 3))
            complete(row, answer, t)
            past[t.family].append(dict(task=t.text, actual=t.key))


class Audit(Relay):
    def reset_turn(self):
        super().reset_turn()
        self.markers = set()

    def chat(self, request):
        import re
        body = json.dumps(request["messages"])
        self.markers.update(re.findall(r"experience-(\d+)-end", body))
        return super().chat(request)


def read(api, family):
    records = []
    for item in api("memory/search")["items"]:
        text = item.get("text", "")
        if not text.startswith("experience-"):
            continue
        _, payload = text.split(" ", 1)
        data = json.loads(payload)
        if data["family"] == family:
            records.append(data)
    return sorted(records, key=lambda x: x["step"])[-6:]


def observe(state, args, trial, i, answer, row):
    probe, api = state
    start = time.monotonic()
    note = dict(family=trial.family, step=trial.step, task=trial.text, actual=trial.key)
    notice = "Outcome notice. Correct option for this job was " + trial.key + "."
    if args.arm in STORED:
        api("memory/save", runId=probe.last_receipt["runId"], expectedRevision=0,
            text=f"experience-{i}-end " + json.dumps(note))
        row["saved"] = any(x["step"] == trial.step for x in read(api, trial.family))
        if not row["saved"]:
            raise RuntimeError("Observation missing from memory search")
    metrics = {}
    ask(state, "persistent", notice, f"feedback-{i}", metrics, conversation=f"job-{i}")
    row.update(feedbackTools=list(probe.tools), feedbackFailure=metrics.get("failure"))
    if args.arm == "discovery":
        before = len(probe.usage)
        queue = drain(api, probe)
        probe.check()
        if probe.capacity:
            raise RuntimeError("Discovery capacity")
        row.update(queueSize=len(queue), discoveryCalls=len(probe.usage)-before,
                   discoveryTools=probe.tools[len(row["feedbackTools"]):])
    row.update(feedbackSeconds=round(time.monotonic()-start, 3), feedbackCalls=len(probe.usage),
               feedbackTokens=sum(u.get("total_tokens", 0) for u in probe.usage))
    row["promiseCount"] = len(api("brain/promises"))


def persistent(args, trials):
    if args.live and os.getenv("ORUX_TEST_DEDICATED_HOST") != "1":
        raise RuntimeError("Dedicated Host required")
    past = defaultdict(list)
    with tempfile.TemporaryDirectory() as root:
        mid = len(trials)//2
        for start, stop in ((0, mid), (mid, len(trials))):
            probe = Audit(args.live)
            with service(Path(root), "host", probe, start == 0, role=ROLE, template=None, window=32768) as (api, _):
                if args.arm == "discovery" and not start:
                    api("brain/discovery-install", intake="automatic", hourly=512)
                    api("brain/discovery-control", action="pause")
                for i in range(start, stop):
                    t = trials[i]
                    row = record(args, t, i)
                    row["restarted"] = bool(start)
                    prompt = t.text
                    if args.arm in FORECAST:
                        history = exposure(past[t.family])
                        evidence = history if args.arm in ("prediction", "both") else ""
                        choice, confidence, cost, _, elapsed = forecast(args, prompt, evidence)
                        if args.arm in ("foreground", "both"):
                            prompt = append(prompt, history)
                        prompt = append(prompt, f"Fallible provisional option {choice}, confidence {confidence}%.")
                        row.update(forecastTokens=cost, forecastSeconds=elapsed, confidence=confidence)
                    if args.arm in STORED:
                        recent = read(api, t.family)
                        row["storedCount"] = len(recent)
                        if args.arm == "readback":
                            prompt = append(prompt, exposure(recent))
                    answer = ask((probe, api), "persistent", prompt, i, row, conversation=f"job-{i}")
                    row.update(sources=len(probe.last_receipt.get("sources") or []),
                               priorMarkers=len(probe.markers),
                               relevantMarkers=sum(trials[int(k)].family == t.family for k in probe.markers
                                                   if int(k) < i))
                    if args.arm in FORECAST:
                        row.update(forecastCorrect=choice == t.key, revised=answer != choice)
                        past[t.family].append(dict(task=t.text, actual=t.key))
                    else:
                        observe((probe, api), args, t, i, answer, row)
                    complete(row, answer, t)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--arm", required=True, choices=ARMS)
    parser.add_argument("--model", required=True, choices=MODELS)
    parser.add_argument("--seed", type=int, choices=SEEDS)
    parser.add_argument("--live", action="store_true")
    parser.add_argument("--smoke", action="store_true")
    args = parser.parse_args()
    configure(args)
    for seed in ([args.seed] if args.seed else SEEDS):
        args.seed = seed
        trials = list(sequence(seed))
        if args.smoke:
            trials = [t for t in trials if t.family == "stable"][:4]
        if args.arm in ("managed", "informed", "fresh"):
            controls(args, trials)
        else:
            persistent(args, trials)
