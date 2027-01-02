"""Probe Luna against isolated native memory indexes. Only --live uses paid inference."""
import argparse
import json
import os
from pathlib import Path
import re
import tempfile

from long_session import MODEL, ROLE, Relay, call, completed, host, provider, submit

# Only the question goes to Luna. The scripted provider verifies the expected
# IDs against SQLite separately. Broad matches can still lead to a correct answer.
CASES = {
    "intersection": ("What is the code for Juniper Harbour?", "juniper harbour", [2],
                     ["Juniper station", "Harbour Juniper", "Harbour ferry"]),
    "union": ("What are the codes for the Garnet and Opal docks?", "garnet OR opal", [1, 3],
              ["Garnet dock", "Amber dock", "Opal dock"]),
    "group": ("I need the codes for Cedar’s kiln and forge.",
              "cedar AND (kiln OR forge)", [2, 4],
              ["Birch forge", "Cedar kiln", "Cedar saw", "Cedar forge", "Birch kiln"]),
    "exclude": ("Which Spruce codes are still current? Leave out retired sites.",
                "spruce NOT retired", [1, 3], ["Spruce north", "Spruce retired", "Spruce south"]),
    "phrase": ("Which code belongs to Silver Gate? The word order matters.",
               '"silver gate"', [3], ["Gate silver", "Silver open gate", "Silver gate"]),
    "prefix": ("I only remember the names start with heli. What are their codes?",
               "heli*", [1, 2], ["Heliotrope shipment", "Helipad inspection", "Perihelion"]),
    "field": ("Which record has Cobalt in its title? I need its code.",
              "title:cobalt", [2], ["Maple " + "sample " * 15 + "cobalt", "Cobalt permit", "Zinc"]),
    "near": ("Which records mention falcon and beacon within two intervening words of each other?",
             "NEAR(falcon beacon, 2)", [1, 3],
             ["Beacon over falcon", "Falcon near the old beacon", "Falcon by red beacon"]),
    "punctuation": ("What was the code for RX-17?", '"RX-17"', [2],
                    ["RX-18", "RX-17", "17 RX"]),
    "paraphrase": ("Which team code do I need for the Ibis release sign-off?",
                   "ibis approval", [3],
                   ["Ibis deployment window", "Finch approval team", "Ibis approval team"]),
}
CODES = ["7394", "1852", "4639", "8271", "5163"]


def probe(state, name, order, live):
    task, reference, matches, corpus = CASES[name]
    if order == "reverse":
        corpus = corpus[::-1]
        matches = [len(corpus) + 1 - i for i in matches]
    expected = sorted(CODES[i-1] for i in matches)
    ids = sorted(f"m{i}" for i in matches)
    text = task + " Return only the matching four-digit codes, comma separated."
    relay = Relay(live, "brain")
    relay.start(1, text)
    seeding = True

    def chat(body):
        if seeding:
            return completed(MODEL, dict(content="OK"))
        if live:
            return relay.send(body)
        relay.observe_results(body["input"])
        answer = dict(content=",".join(expected))
        if not relay.rounds:
            answer = call("search_memory", query=reference)
        result = completed(MODEL, answer)
        relay.observe_response(result)
        return result

    with provider(state, chat=chat, window=None) as (config, _):
        path = Path(config["ORUX_MODEL_PROFILES"])
        profile, = json.loads(path.read_text())
        profile.update(Model=MODEL, ReasoningEffort="low", ChatSimulator=False)
        path.write_text(json.dumps([profile]))
        config.update(ORUX_REQUEST_BYTES="24576", Limits__ProviderSeconds="120")
        with host(state, True, configuration=config) as api:
            api("brain/setup", model="check", profile="none", identity="Atlas", instructions=ROLE)
            for i, row in enumerate(corpus):
                message = f"{row}. Code {CODES[i]}."
                submit(api, "brain", "seed", f"seed-{i}", message)
            seeding = False
            try:
                reply, _ = submit(api, "brain", "test", "question", text)
            except RuntimeError as error:
                if not live:
                    raise
                reply = ""
                failure = str(error)
            else:
                failure = None
            if relay.error:
                raise relay.error
    searches = [s for r in relay.rounds for s in r["searches"]]
    exact = [sorted(s.get("ids") or []) == ids and s.get("nextCursor") is None for s in searches]
    result = dict(case=name, order=order, live=live, question=text, expected=expected,
                  expected_ids=ids, answer=reply, failure=failure,
                  correct=sorted(re.findall(r"\b\d{4}\b", reply)) == expected,
                  first_exact=bool(exact and exact[0]), any_exact=any(exact),
                  searches=searches, tools=relay.tools, calls=len(relay.rounds))
    print(json.dumps(result), flush=True)
    if not live:
        assert any(exact), result


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--order", choices=["forward", "reverse"], required=True)
    parser.add_argument("--live", action="store_true")
    args = parser.parse_args()
    if args.live and not os.getenv("ORUX_TESTING_OPENAI_KEY"):
        parser.error("Missing evaluation key")
    for case in CASES:
        with tempfile.TemporaryDirectory() as folder:
            probe(Path(folder), case, args.order, args.live)
