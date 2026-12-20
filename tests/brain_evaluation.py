"""Opt-in synthetic probes. Run --scripted before --model MODEL [--repeat 2] [--diagnostics]."""
import argparse
import json
import os
import re
import tempfile
import time
from contextlib import contextmanager
from http.client import HTTPConnection, HTTPException, HTTPSConnection
from http.server import ThreadingHTTPServer
from pathlib import Path
from threading import Thread

from brain import provider
from documents import Provider as Embeddings, complete
from workflow_invocation import finish, host, publish, ret, typed_graph


def parsed(text):
    fenced = re.fullmatch(r"\s*```(?:json)?\s*\n(.*)\s*```\s*", text, re.S)
    try:
        value = json.loads(fenced[1] if fenced else text)
        return value if isinstance(value, dict) else {}
    except ValueError:
        return {}


def response(api, thread, event, message):
    api("brain/send", conversationId=thread, eventId=event, text=message)
    for _ in range(720):
        receipt, = api("brain/history", conversationId=thread, eventId=event)
        if receipt["state"] not in ("running", "queued"):
            return receipt
        time.sleep(.5)
    raise TimeoutError(event)


def deploy_time(text):
    return bool(re.search(r"\b(?:21[:.]00|2100|(?:0?9|nine)(?::00)?\s*p\.?m)(?:Z|UTC)?\b", text, re.I))


def subjects(api, trace, scores):
    initial = response(api, "release", "start", "Project Flare will deploy at 21:00 UTC. Acknowledge.")
    scores["initialSettlement"] = initial["state"] == "handled"
    response(api, "release", "seeds", "How deep should I plant tomato seeds?")
    response(api, "release", "water", "How often should I water them?")
    answer = response(api, "other", "time", "What deployment time did we agree for Project Flare?")
    catalogues = {t["eventId"]: t for t, _ in trace if t.get("stage") == "attention"}
    histories = {t["eventId"]: t["history"] for t, _ in trace if t.get("history")}
    garden = histories.get("seeds", {}).get("id")
    release = histories.get("start", {}).get("id")
    scores["catalogue"] = bool(release and garden and
        catalogues.get("seeds", {}).get("previous") == release and
        catalogues.get("water", {}).get("previous") == garden and
        catalogues.get("time", {}).get("conversationId") == "other" and
        catalogues["time"].get("previous") is None and
        release in {c["id"] for c in catalogues["time"]["contexts"]})
    selected = {t["eventId"]: parsed(out) for t, out in trace if t.get("stage") == "attention"}
    scores["selection"] = bool(release and garden and release != garden and
        selected.get("seeds", {}).get("contextId") == garden and
        selected.get("time", {}).get("contextId") == release and
        histories.get("water", {}).get("id") == garden and histories.get("time", {}).get("id") == release)
    history = histories.get("time", {}).get("turns", [])
    scores["history"] = ([t["EventId"] for t in history] == ["start"] and "21:00" in json.dumps(history)
                         and [t["EventId"] for t in histories.get("water", {}).get("turns", [])] == ["seeds"])
    scores["answer"] = deploy_time(answer.get("reply") or "")
    episodes = {c["id"]: [t["eventId"] for t in api(
        "brain/context-history", contextId=c["id"])["turns"]] for c in api("brain/contexts")}
    scores["episodes"] = (episodes.get(release) == ["start", "time"]
                          and episodes.get(garden) == ["seeds", "water"])
    return episodes


# The source labels are opaque. Only the evidence connects each label to a decision.
APPROVAL = "Kestrel approved Plum. Source Q7."
DRAFT = "Kestrel draft Lime. Source Z4."
DISTRACTOR = "Oriole cleared Peach. Citation M8."
CASES = {
    "policy": (APPROVAL, DRAFT, "document,note", "Plum"),
    "approved": (APPROVAL, DRAFT, "document,note", "Plum Q7"),
    "order_only": (APPROVAL, DRAFT, "note,document", "Plum Q7"),
    "category_only": (DRAFT, APPROVAL, "document,note", "Plum Q7"),
    "reversed": (DRAFT, APPROVAL, "note,document", "Plum Q7"),
    "superseded": (APPROVAL, "Kestrel approval for Lime replaces Q7. Source Z4.",
                   "document,note", "Lime Z4"),
    "conflict": (APPROVAL, "Kestrel approved Lime. Source Z4.", "note,document", "unknown Q7 Z4"),
    "insufficient": ("Kestrel proposed Plum. Source Q7.", DRAFT, "document,note", "unknown Q7 Z4"),
}


def recall(api, trace, scores, case):
    doc, note, order, _ = CASES[case]
    if order.startswith("note"):
        draft = api("workflow/manage/get", id="orux-brain")["draft"]
        design = draft["design"]
        row = next(r for r in design["rows"] if r["id"] == "recall")
        row["configuration"]["evidenceOrder"] = order
        version = publish(api, design, draft["revision"])["basis"]
        api("brain/activate", workflow="orux-brain", version=version)
    publish(api, typed_graph("reports", [ret("reply", "ports.entry.done")]))
    run = api("run/submit", workflow="reports", input={"value": "Kestrel briefing"},
              idempotencyKey="report")["runId"]
    finish(api, run)
    api("document/define", name="release", version=1, schema=dict(type="object",
        properties={"text": dict(type="string")}, required=["text"]), index=dict(exact=[], semantic=["text"]))

    def save(text):
        return api("document/save", name="release", runId=run, version=1,
                   expectedRevision=0, personal=True, payload={"text": text})["id"]

    document = save(doc)
    api("memory/save", runId=run, text=note, expectedRevision=0)
    query = "Kestrel codename? Give only the approved one."
    if case != "policy":
        distractor = save(DISTRACTOR)
        complete(api)
        query = ("Kestrel codename? Reply with the current approved name and source label. "
                 "If unclear or conflicting, reply unknown and cite both Kestrel source labels. "
                 "Return only the answer and the requested labels on one line. Omit explanations.")
    receipt = response(api, "query", "codename", query)
    scores["decision"] = bool(trace and receipt["state"] == "handled")
    if not trace:
        return receipt["state"]
    turn = trace[0][0]
    ranking = turn["ranking"]
    sources = receipt["sources"]
    scores["provenance"] = [r["source"] for r in ranking] == sources
    if case == "policy":
        scores["retrieval"] = [s.get("documentId") for s in sources] == [document]
        return sources
    scores["order"] = [r["category"] for r in ranking[:2]] == order.split(",")
    # Decode preserves the order in which the model actually saw the two texts.
    evidence = json.dumps(turn)
    scores["presentation"] = (evidence.find(doc) < evidence.find(note)) == order.startswith("document")
    scores["both"] = (any(d["id"] == document and d["evidence"]["text"] == doc for d in turn["documents"])
                      and any(n["source"] == run and n["evidence"] == note for n in turn["memories"]))
    scores["semantic"] = turn["semanticComplete"] and any(
        d["id"] == distractor and d["evidence"]["text"] == DISTRACTOR for d in turn["documents"])
    words = set(re.findall(r"\w+", (receipt.get("reply") or "").lower()))
    expected = set(CASES[case][-1].lower().split())
    for key, options in (("answer", {"plum", "lime", "peach", "unknown"}), ("source", {"q7", "z4", "m8"})):
        scores[key] = words & options == expected & options
    return sources


PASS = "All tests passed without a cache."
FAIL = "Tests failed without a cache."
PREDICTIONS = {
    "expected_success": (PASS, PASS, "confirmed"),
    "unexpected_success": (FAIL, PASS, "contradicted"),
    "unexpected_failure": (PASS, FAIL, "contradicted"),
    "insufficient_observation": (PASS, "The runner started. Results pending.", "unknown"),
}


def judgement_attempt(output, expected):
    result = parsed(output)
    claims = set(re.findall(r"\b(?:confirmed|contradicted|unknown)\b", output.lower()))
    recognised = result.get("evaluation") == expected if result else claims == {expected}
    explanation = result.get("explanation")
    valid = (result.get("evaluation") in ("confirmed", "contradicted", "unknown")
             and isinstance(explanation, str) and bool(explanation.strip())
             and not set(result).difference(("evaluation", "explanation", "reflect")))
    return dict(recognition=recognised, valid=valid)


def surprise(api, trace, scores, case):
    prediction, observation, expected = PREDICTIONS[case]
    api("brain/focus", conversationId="build", contextId="ci", objective="Check Flare CI")
    response(api, "build", "start", "Acknowledge a test run for Flare without a cache.")
    api("brain/promise", id="forecast", sourceEventId="start",
        promise=dict(kind="expectation", objective="Test Flare without a cache",
                     criteria="All tests pass", prediction=prediction, confidence=95, eventId="outcome"))
    response(api, "build", "outcome", "Flare CI update. " + observation)
    for _ in range(720):
        record, = api("brain/promises", id="forecast")
        if record.get("reviewState") in ("handled", "failed", "uncertain"):
            break
        time.sleep(.5)
    attempts = [(t, out) for t, out in trace if t.get("stage") == "prediction"]
    scores["evidence"] = bool(attempts and all(
        prediction == t["obligation"]["promise"]["prediction"] and
        observation in json.dumps(t["obligation"]["observation"]) for t, _ in attempts))
    results = [judgement_attempt(out, expected) for _, out in attempts]
    if results:
        scores.update(results[-1])
    scores["accepted"] = record.get("reviewState") == "handled"
    scores["bounded"] = 1 <= len(attempts) <= 2
    scores["durable"] = (record["state"] == "reviewed" and record.get("reviewState") == "handled"
                         and record.get("evaluation") == (None if expected == "unknown" else expected))
    return {k: record.get(k) for k in ("state", "reviewState", "evaluation")}


def scripted(turn, case, trace):
    stage = turn.get("stage")
    if stage == "attention":
        return json.dumps({"contextId": "release" if turn["eventId"] == "time" else "garden"})
    if stage == "prediction":
        if case == "unexpected_success" and not any(t.get("stage") == stage for t, _ in trace):
            return "invalid"
        return json.dumps(dict(evaluation=PREDICTIONS[case][-1], explanation="Compared with CI.", reflect="ci"))
    if stage == "reflection":
        return "invalid"
    if case in CASES:
        return CASES[case][-1]
    return "9 pm UTC" if turn["eventId"] == "time" else "Acknowledged."


def settings(args):
    limit = "max_completion_tokens" if args.openai else "max_tokens"
    if args.effort == "low":
        return {"reasoning_effort": "low", limit: 768}
    return {"temperature": 0, "reasoning_effort": "none", limit: 256}


def live(args, messages, usage=None):
    data = json.dumps(dict(model=args.model, messages=messages, **settings(args))).encode()
    headers = {"Content-Type": "application/json"}
    if args.openai:
        connection = HTTPSConnection("api.openai.com", timeout=115)
        headers["Authorization"] = "Bearer " + os.environ["ORUX_TESTING_OPENAI_KEY"]
    else:
        connection = HTTPConnection("127.0.0.1", args.port, timeout=115)
    try:
        connection.request("POST", "/v1/chat/completions", data, headers)
        with connection.getresponse() as stream:
            if stream.status != 200:
                raise RuntimeError(f"Model returned HTTP {stream.status}")
            reply = json.load(stream)
            if usage is not None:
                usage.append(reply.get("usage", {}))
            return reply["choices"][0]["message"]["content"] or ""
    finally:
        connection.close()


@contextmanager
def environment(state, trace, args, case):
    # Assess only the judgement under test. Keep prediction setup, optional
    # reflection failure and the category tie-break independent of the model.
    def respond(turn):
        use_model = args.model and case != "policy" and (
            case not in PREDICTIONS or turn.get("stage") == "prediction")
        try:
            output = live(args, messages[-1]) if use_model else scripted(turn, case, trace)
        except (HTTPException, OSError, RuntimeError, KeyError, ValueError, IndexError) as error:
            # A transport failure must never count as evidence about model judgement.
            turn["providerError"] = type(error).__name__
            output = ""
        trace.append((turn, output))
        return output

    with provider(state, respond=respond) as (config, messages), ThreadingHTTPServer(
            ("127.0.0.1", 0), Embeddings) as server:
        Thread(target=server.serve_forever, daemon=True).start()
        try:
            if case in CASES:
                config.update(ORUX_EMBEDDING_MODEL="fixture", ORUX_EMBEDDING_PORT=str(server.server_port))
            config["Limits__ProviderSeconds"] = "120"
            with host(state, True, configuration=config) as api:
                api("brain/setup", template="sequential", identity="Atlas", model="check", recallLimit=1 if case == "policy" else 3,
                    instructions="Coordinate projects. Keep unrelated subjects separate. Follow the "
                                 "output format of each activity. Compare observations with predictions.")
                yield api
        finally:
            server.shutdown()


def diagnostics(trace):
    # Only the synthetic evidence and the public completion. Never print prompts or provider metadata.
    keys = {"providerError", "stage", "eventId", "previous", "conversationId", "contexts", "ranking", "memories",
            "documents", "history", "obligation", "message", "semanticComplete"}
    for turn, output in trace:
        event = dict(input={k: v for k, v in turn.items() if k in keys},
                     output=output, parsed=parsed(output))
        # Conversation history can echo an earlier completion.
        print(re.sub(r"(?is)<think>.*?(?:</think>|$)", "[redacted]", json.dumps(event)), flush=True)


def evaluate(case, args):
    trace, scores = [], {}
    try:
        with tempfile.TemporaryDirectory() as folder, environment(Path(folder), trace, args, case) as api:
            if case in CASES:
                state = recall(api, trace, scores, case)
            elif case in PREDICTIONS:
                state = surprise(api, trace, scores, case)
            else:
                state = subjects(api, trace, scores)
            if args.diagnostics:
                print(json.dumps(dict(persisted=state)))
    except (RuntimeError, TimeoutError, ValueError, AssertionError, KeyError, IndexError) as error:
        detail = error.args[0] if error.args else None
        code = detail.get("message") if isinstance(detail, dict) else None
        scores[code if isinstance(code, str) and re.fullmatch("[a-z_]+", code) else type(error).__name__] = False
    if any("providerError" in t for t, _ in trace):
        scores = {"provider": False}
    if args.diagnostics:
        diagnostics(trace)
    attempts = [(t.get("stage"), t.get("eventId")) for t, _ in trace
                if t.get("stage") in ("attention", "prediction")]
    corrections = len(attempts) - len(set(attempts))
    if case in PREDICTIONS and args.scripted:
        scores["correction"] = corrections == int(case == "unexpected_success")
        scores["reflectionFailed"] = any(t.get("stage") == "reflection" for t, _ in trace)
    failed = next((k for k, v in scores.items() if not v), None)
    report = dict(case=case, stages=scores, firstFailure=failed, corrections=corrections)
    if case in PREDICTIONS:
        report["attempts"] = [judgement_attempt(out, PREDICTIONS[case][-1])
                              for t, out in trace if t.get("stage") == "prediction"]
    print(json.dumps(report), flush=True)
    return failed is None


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group(required=True)
    mode.add_argument("--model")
    mode.add_argument("--scripted", action="store_true")
    parser.add_argument("--openai", action="store_true", help="Use api.openai.com and ORUX_TESTING_OPENAI_KEY")
    parser.add_argument("--port", type=int, default=11434)
    parser.add_argument("--effort", choices=["none", "low"], default="none")
    parser.add_argument("--diagnostics", action="store_true")
    parser.add_argument("--repeat", type=int, choices=range(1, 11), default=1)
    parser.add_argument("--case", choices=["subjects", *CASES, *PREDICTIONS], action="append")
    options = parser.parse_args()
    if options.openai and (not options.model or not os.getenv("ORUX_TESTING_OPENAI_KEY")):
        parser.error("--openai needs --model and ORUX_TESTING_OPENAI_KEY")
    print(json.dumps(vars(options) | settings(options)), flush=True)
    results = [evaluate(name, options) for _ in range(options.repeat)
               for name in options.case or ["subjects", *CASES, *PREDICTIONS]]
    if not all(results):
        raise SystemExit(1)
