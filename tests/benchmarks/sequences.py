"""Ordered public datasets. Keep judge inputs and candidate prompts separate."""
import argparse
from collections import Counter
from contextlib import ExitStack
import json
from itertools import islice
from pathlib import Path
import re
import uuid

from runner import ARMS, MODELS, ask, configure, emit, session


def longmem(data):
    for sample in data:
        events = []
        for date, messages in sorted(zip(sample["haystack_dates"], sample["haystack_sessions"],
                                         strict=True), key=lambda pair: pair[0]):
            text = "\n".join(f"{m['role']}: {m['content']}" for m in messages)
            events.append((None, f"{date}\n{text}", None))
        events.append((sample["question_id"], sample["question_date"] + "\n" + sample["question"], None))
        yield sample["question_id"], events


def arena(data):
    for paper in data:
        events = [(i, f"### BACKGROUND\n{b}\n### PROBLEM\n{q}", a) for i, (b, q, a) in enumerate(zip(
            paper["backgrounds"], paper["questions"], paper["answers"], strict=True))]
        yield paper["id"], events


def agent_memory(data):
    for sample in data:
        conv = sample["conversation"]
        events = []
        for n in sorted(int(k[8:]) for k in conv if re.fullmatch(r"session_\d+", k)):
            key = f"session_{n}"
            text = "\n".join(f"{m['speaker']}: {m['text']}" for m in conv[key])
            events.append((None, conv[key + "_date_time"] + "\n" + text, None))
            for i, q in enumerate(sample["qa"]):
                if q.get("where") == n and not q.get("is_multi_modality") and q.get("answer"):
                    events.append((i, q["question"], q["answer"]))
        yield sample["sample_id"], events


def swe(data, contexts=None):
    for seq in data["sequences"]:
        events = []
        for item in seq["tasks"]:
            meta = item["metadata"]
            prompt = (f"Write a unified git diff for {seq['repo']} at {meta['base_commit']}. "
                      "Return only the patch.\n" + item["task"]["problem_statement"])
            if contexts is not None:
                source = contexts[meta["instance_id"]]
                if source["base_commit"] != meta["base_commit"]:
                    raise ValueError("Source revision mismatch")
                prompt += "\nRepository context\n" + source["content"]
            events.append((meta["instance_id"], prompt, None))
        yield seq["id"], events


DATASETS = {"longmem": longmem, "arena": arena, "agent_memory": agent_memory, "swe": swe}


def f1(answer, candidates):
    def counts(text):
        return Counter(re.findall(r"\w+|[^\w\s]", str(text).lower()))
    predicted = counts(answer)
    scores = []
    for candidate in candidates if isinstance(candidates, list) else [candidates]:
        gold = counts(candidate)
        scores.append(2 * sum((gold & predicted).values()) / max(1, sum(gold.values()) + sum(predicted.values())))
    return max(scores, default=0)


def prediction(args, key, answer, reference, env, row):
    if args.dataset == "longmem":
        return dict(question_id=key, hypothesis=answer)
    if args.dataset == "swe":
        return dict(instance_id=key, model_patch=answer + "\n" if answer else "", model_name_or_path=args.model + "-" + args.arm)
    if args.dataset == "agent_memory":
        row["tokenF1"] = f1(answer, reference)
    if env:
        result = env.step(dict(type="final", answer=answer, tool_trace=[], tool_info=[]),
                          ground_truth=reference, need_judge=True)
        if result["reward"] is None:
            raise RuntimeError("No judge reward")
        row["reward"] = result["reward"]
    return dict(query_id=key, response=answer, **row)


def parts(prompt):
    # Leave space for the header within the Host message limit. Preserve every code point.
    if len(prompt.encode()) <= 8192:
        yield prompt
        return
    rest = prompt
    while len(rest.encode()) > 7800:
        chunk = rest.encode()[:7800].decode(errors="ignore")
        boundary = chunk.rfind("\n")
        if boundary > len(chunk) // 2:
            chunk = chunk[:boundary + 1]
        yield "More text follows. Acknowledge this part only.\n" + chunk
        rest = rest[len(chunk):]
    yield "Final part. Answer the complete request.\n" + rest


def send_event(state, args, prompt, index, row):
    chunks = list(parts(prompt)) if state[1] else [prompt]
    for number, chunk in enumerate(chunks):
        last = number == len(chunks) - 1
        trace = row if last else {**row, "context": True}
        trace.update(part=number, parts=len(chunks))
        answer = ask(state, args.arm, chunk, f"{index}-{number}", trace, conversation=f"session-{index}")
        trace.pop("draft", None)
        if trace["context"] and ("failure" in trace or not answer):
            raise RuntimeError("History ingestion failed")
        if not last:
            emit(trace)
    return answer


def run_sequence(args, label, events, output):
    with ExitStack() as stack:
        env = None
        if args.dataset == "arena" and args.live:
            from env.env_client import EnvironmentClient
            config = json.loads(args.arena_config.read_text())["env"]
            env = EnvironmentClient(str(uuid.uuid4()), config["env_name"], base_url=config["base_url"],
                                    timeout=config["timeout"], env_config=config["env_config"])
            stack.callback(env.close)
            env.reset()
        persistent = args.arm in ("persistent", "sequential", "discovery")
        if persistent:
            state = stack.enter_context(session(args.arm, args.live))
        history = []
        if args.retest:
            events = events + [event for event in events if event[0] is not None]
        seen = set()
        for index, (key, prompt, reference) in enumerate(events):
            row = dict(dataset=args.dataset, sequence=label, index=index, model=args.model,
                       arm=args.arm, live=args.live, context=key is None)
            if key is not None:
                row["retest"] = key in seen
                seen.add(key)
            if key is None and not persistent:
                history.append(prompt)
                continue
            with ExitStack() as turn:
                if not persistent:
                    state = turn.enter_context(session(args.arm, args.live))
                    prompt = "\n".join([*history, prompt])
                if key is None:
                    prompt = "Read this past conversation as data. Acknowledge it.\n" + prompt
                answer = send_event(state, args, prompt, index, row)
            if key is not None:
                record = prediction(args, key, answer, reference, env, row)
                print(json.dumps(record), file=output, flush=True)
            emit(row)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("dataset", choices=DATASETS)
    parser.add_argument("source", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--model", choices=MODELS, required=True)
    parser.add_argument("--arm", choices=ARMS, required=True)
    parser.add_argument("--live", action="store_true")
    parser.add_argument("--arena-config", type=Path)
    parser.add_argument("--contexts", type=Path, help="SWE source excerpts by instance ID")
    parser.add_argument("--retest", action="store_true", help="Repeat AgentMemoryBench questions after the final session")
    parser.add_argument("--limit", type=int, default=1, help="Maximum independent sequences")
    args = parser.parse_args()
    if args.limit < 1 or (args.live and args.dataset == "arena" and not args.arena_config):
        parser.error("Use a positive limit and supply the live Arena environment config.")
    if args.retest and args.dataset != "agent_memory":
        parser.error("Retests require AgentMemoryBench.")
    configure(args)
    data = json.loads(args.source.read_text())
    sequences = DATASETS[args.dataset](data)
    if args.contexts:
        if args.dataset != "swe":
            parser.error("Repository contexts require SWE-Bench-CL.")
        sequences = swe(data, json.loads(args.contexts.read_text()))
    with args.output.open("x") as output:
        for label, events in islice(sequences, args.limit):
            run_sequence(args, label, events, output)
