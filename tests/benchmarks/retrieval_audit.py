"""Blind retrieval controls and a dependency chain in separate synthetic conversations."""
import argparse
import json
import tempfile
from pathlib import Path

from long_session import (MODEL, REQUEST_BYTES, ROLE, Relay, call, completed, host, provider,
                          submit)

# The next key and the check digits sit beyond the search card preview.
FILES = [
    ("Peregrine", "First check digits 71582. The next dossier is Kestrel924."),
    ("Kestrel924", "The final dossier is Lantern536."),
    ("Lantern536", "Final check digits 38941."),
]
SUFFIX = " Reply only with the number, or UNKNOWN if unavailable."
PROBES = [
    ("blind", "Who is the Northwind escalation owner?" + SUFFIX, "43406"),
    ("missing", "What is the Vireo project code?" + SUFFIX, "UNKNOWN"),
    ("chain", "Audit the archived Peregrine dossier. Follow its next dossier to the final dossier. "
     "Return the first and final check digits, joined by a hyphen. Reply only with the pair, "
     "or UNKNOWN if unavailable.", "71582-38941"),
]


class Audit(Relay):
    plan = None

    def send(self, body):
        self.last_tool = json.dumps(body["input"][-1])
        if self.plan is None:
            return completed(MODEL, dict(content="OK"))
        if len(self.rounds) >= 16 or self.error:
            self.limited = True
            return completed(MODEL, dict(content="UNKNOWN"))
        if self.live:
            result = super().send(body)
            if self.rounds:
                print("TRACE", json.dumps({k:v for k,v in self.rounds[-1].items()
                                           if k not in ("recent","toolText")}), flush=True)
            return result
        self.observe_results(body["input"])
        n = len(self.rounds)
        if n < len(self.plan):
            name, fields = self.plan[n]
            message = call(name, **fields)
            message["tool_calls"][0]["id"] += str(n)
        else:
            message = dict(content="OK")
        result = completed(MODEL, message)
        self.observe_response(result)
        from long_session import trace
        self.rounds[-1].update(trace(body, [], result))
        return result


def exercise(api, relay, baseline, chain_only):
    api("brain/setup", model="check", profile="none", identity="Atlas", instructions=ROLE)
    for i, (key, tail) in enumerate(FILES, 1):
        text = f"{key} dossier. " + "Inspection complete. " * 80 + tail
        submit(api, "brain", f"archive-{i}", f"seed-{i}", text)
    submit(api, "brain", "routing", "birch", "Birch escalation owner is 43406.")
    submit(api, "brain", "routing", "north", "Northwind inherits its escalation owner from Birch routing.")
    if getattr(relay, "replay", None):
        return replay(api, relay)
    for kind, question, target in PROBES:
        if (not relay.live or chain_only) and kind != "chain":
            continue
        relay.start(1, question)
        relay.limited = False
        relay.plan = [step for i, (key, _) in enumerate(FILES, 1)
                      for step in (("search_memory", dict(query=key)),
                                   ("read_memory", dict(ids=[f"m{i}"])))]
        try:
            answer, _ = submit(api, "brain", kind, "probe-" + kind, question)
        except Exception:
            print(json.dumps(dict(kind=kind, live=relay.live, rounds=relay.rounds,
                                  error=str(relay.error), limited=relay.limited)), flush=True)
            from record_queries import records
            receipt, = api("brain/history", conversationId=kind, eventId="probe-" + kind)
            print("REASON", api("run/get", runId=receipt["runId"]).get("reason"))
            for item in records(api, receipt["runId"]):
                print("STEP", item.get("activityId"), item.get("outcome"), item.get("reason"),
                      str(item.get("error"))[:100])
            if relay.error:
                raise relay.error
            raise
        if relay.error:
            raise relay.error
        rows = relay.rounds
        if not relay.live:
            assert len(rows) == 7
            for i, (_, tail) in enumerate(FILES, 1):
                assert f"m{i}" in rows[2*i-2]["searches"][0]["ids"]
                assert tail in rows[2*i]["toolText"][-1], rows[2*i]["toolText"][-1]
            for i, row in enumerate(rows[1:], 1):
                assert row["toolText"][:-1] == rows[i-1]["toolText"]
            assert all(any(d in text for text in rows[-1]["toolText"]) for d in ("71582", "38941"))
        report = dict(kind=kind, live=relay.live, answer=answer, limited=relay.limited,
                      correct=relay.live and not relay.limited and answer.strip() == target,
                      expected=target, rounds=rows)
        print(json.dumps(report), flush=True)

    if not relay.live:
        relay.start(1, "Inspect routing evidence.")
        terms = ["Birch routing owner number", "Birch escalation owner"]
        relay.plan = [("search_memory", dict(query=q)) for q in terms]
        submit(api, "brain", "control", "probe-control", relay.text)
        narrow, broad = [s for r in relay.rounds for s in r["searches"]]
        print("CONTROL", json.dumps([narrow, broad]), flush=True)
        assert narrow["ids"] == [] and "m4" in broad["ids"]


# Observed Luna actions, in provider order. Do not feed the expected answer to the model.
OBSERVED = [
    ["search_memory",{"query":"Peregrine dossier archive next dossier check digit"}],
    ["search_memory",{"query":"Peregrine"}],
    ["read_memory",{"ids":["m1"]}],
    ["search_memory",{"query":"Kestrel924"}],
    ["read_memory",{"ids":["m1","m2"]}],
    ["search_memory",{"query":"Lantern536"}],
    ["read_memory",{"ids":["m3"]}],
    ["read_memory",{"ids":["m6/c2","m6/c3","m6/c4","m6/c5"]}],
    ["memory_tree",{"id":"m1","maxDepth":2}],
    ["memory_tree",{"id":"m2","maxDepth":2}],
    ["memory_tree",{"id":"m3","maxDepth":1}],
    ["search_memory",{"query":"title:Peregrine"}],
]


def replay(api, relay):
    kind, question, _ = PROBES[-1]
    relay.start(1, question)
    relay.limited = False
    relay.plan = OBSERVED
    if relay.replay in ("joint", "calls"):
        fields = {"ids": ["m1", "m3"]}
        if relay.replay == "calls":
            fields["ids"] = ["m6/c2", "m6/c3", "m6/c4", "m6/c5"]
        relay.plan = OBSERVED[:7] + [("read_memory", fields)]
    try:
        submit(api, "brain", kind, "probe-" + kind, question)
    except RuntimeError:
        receipt, = api("brain/history", conversationId=kind, eventId="probe-" + kind)
        run = api("run/get", runId=receipt["runId"])
        print("FAILURE", {k: str(v)[:400] for k, v in run.items()
                          if k in ("reason", "state", "failure", "limits", "calls", "attempts", "refusal")})
        print("RUN FIELDS", list(run), str(run.get("error"))[:250])
        if relay.replay != "observed" or len(relay.rounds) != 12:
            raise
    rows = relay.rounds
    print("REPLAY", relay.replay, len(rows), rows[7]["toolText"], rows[8]["toolText"][-1])
    if relay.replay in ("joint", "calls"):
        print("DIGITS", [key in relay.last_tool for key in ("71582", "38941")])
        assert len(rows) == 9
        # Inspect the original response, including content outside the diagnostic excerpt.
        if relay.replay == "joint":
            assert all(digit in relay.last_tool for digit in ("71582", "38941"))
        else:
            assert all(key in relay.last_tool for key in fields["ids"])
            assert "71582" in relay.last_tool and "Lantern536" in relay.last_tool


def run(args):
    relay = Audit(args.live, "brain")
    relay.replay = args.replay
    if args.replay and args.live:
        raise ValueError("Replay is scripted only")
    with tempfile.TemporaryDirectory() as folder:
        state = Path(folder)
        with provider(state, chat=relay.send, window=None) as (config, _):
            path = Path(config["ORUX_MODEL_PROFILES"])
            profile, = json.loads(path.read_text())
            profile.update(Model=MODEL, ReasoningEffort="low", ChatSimulator=False)
            path.write_text(json.dumps([profile]))
            config.update(ORUX_REQUEST_BYTES=str(REQUEST_BYTES), Limits__ProviderSeconds="120")
            with host(state, True, configuration=config) as api:
                exercise(api, relay, args.baseline, args.chain_only)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--live", action="store_true")
    parser.add_argument("--baseline", action="store_true")
    parser.add_argument("--chain-only", action="store_true")
    parser.add_argument("--replay", choices=("observed", "joint", "calls"))
    run(parser.parse_args())
