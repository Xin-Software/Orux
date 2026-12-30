"""Refuse incomplete, repeated or unpaired live runs."""
import argparse
from collections import defaultdict
from itertools import product
import json
from math import comb
from pathlib import Path
from statistics import mean

from deliberation import ARMS as DELIBERATION
from gym_run import ARMS, MODELS, FAMILIES, PROFILES, native


def collect(lines, profile, families=FAMILIES, arms=ARMS, models=MODELS):
    seed, size, repeats = PROFILES[profile]
    expected = set(product(models, arms, families, range(size), range(repeats)))
    hashes = {}
    policies = set()
    results = {}
    for line in lines:
        if not line.startswith("RESULT "):
            continue
        row = json.loads(line[7:])
        key = tuple(row[k] for k in ("model", "arm", "family", "index", "repeat"))
        if key not in expected or row["profile"] != profile or row["seed"] != seed or not row["live"]:
            raise ValueError(f"Unexpected or duplicate trial {key}")
        if (not 0 <= row["score"] <= 1 or row["calls"] < 1 or row["tokens"] < 1
                or row.get("transport") != "responses"):
            raise ValueError(f"Invalid trial {key}")
        # Archived 2026-12-30 records predate the output policy field.
        policies.add(row.get("outputPolicy", "legacy-768"))
        if len(policies) != 1:
            raise ValueError("Cannot compare different output policies in one report")
        expected.remove(key)
        pair = (row["promptHash"], row["referenceHash"])
        if hashes.setdefault(key[2:4], pair) != pair:
            raise ValueError(f"Unpaired trial {key}")
        results[key] = row
    if expected:
        raise ValueError(f"Missing {len(expected)} trials including {min(expected)}")
    return results


def paired_probability(wins, losses):
    """Exact two-sided McNemar test on discordant pairs."""
    n = wins + losses
    return min(1, 2 * sum(comb(n, i) for i in range(min(wins, losses) + 1)) / (2 ** n))


def summaries(results, reference="direct"):
    groups = defaultdict(list)
    for (model, arm, *case), row in results.items():
        baseline = results[model, reference, *case]
        groups[model, arm].append((row, baseline))
    for (model, arm), pairs in sorted(groups.items()):
        rows = [r for r, _ in pairs]
        solved = sum(r["score"] == 1 for r in rows)
        tokens = sum(r["tokens"] for r in rows)
        gained = sum(r["score"] == 1 > b["score"] for r, b in pairs)
        lost = sum(b["score"] == 1 > r["score"] for r, b in pairs)
        repeated = any(r["repeat"] for r in rows)
        repeated_scores = defaultdict(list)
        for r in rows:
            repeated_scores[r["family"], r["index"]].append(r["score"] == 1)
        consistent = sum(len(set(values)) == 1 for values in repeated_scores.values())
        yield dict(model=model, arm=arm, reference=reference, trials=len(rows), solved=solved,
                   outputPolicy=rows[0].get("outputPolicy", "legacy-768"),
                   outputLimitHits=sum(r.get("limit") == "max_output_tokens" for r in rows)
                   if all("limit" in r for r in rows) else None,
                   consistentFraction=consistent / len(repeated_scores) if repeated else None,
                   meanReward=round(mean(r["score"] for r in rows), 4),
                   gained=gained, lost=lost,
                   pairedP=None if repeated or arm == reference else paired_probability(gained, lost),
                   failures=sum("failure" in r for r in rows),
                   tokens=tokens, tokensPerSuccess=round(tokens / solved) if solved else None,
                   calls=sum(r["calls"] for r in rows),
                   meanSeconds=round(mean(r["seconds"] for r in rows), 2))


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("logs", nargs="+", type=Path)
    parser.add_argument("--profile", choices=PROFILES, default="quick")
    parser.add_argument("--arms", nargs="+", choices=(*ARMS, "managed", *native.ARMS, *DELIBERATION), default=ARMS)
    parser.add_argument("--reference", "--control", choices=(*ARMS, "managed", *native.ARMS, *DELIBERATION))
    parser.add_argument("--models", nargs="+", choices=MODELS, default=MODELS)
    parser.add_argument("--families", nargs="+", choices=FAMILIES, default=FAMILIES)
    parser.add_argument("--by-family", action="store_true")
    args = parser.parse_args()
    reference = args.reference or ("managed" if "managed" in args.arms else "direct")
    if reference not in args.arms:
        parser.error("Include the reference in --arms.")
    lines = (line for log in args.logs for line in log.read_text().splitlines())
    results = collect(lines, args.profile, args.families, args.arms, args.models)
    if args.by_family:
        report = {family: list(summaries({k: v for k, v in results.items() if k[2] == family}, reference))
                  for family in args.families}
    else:
        report = list(summaries(results, reference))
    print(json.dumps(report, indent=2))
