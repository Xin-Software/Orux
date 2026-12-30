"""Compare external judgements or per-question metrics on identical sequences."""
import argparse
import json
from pathlib import Path
from statistics import mean


def scores(dataset, path):
    if dataset == "swe":
        report = json.loads(path.read_text())
        good, bad = set(report["resolved_ids"]), set(report["unresolved_ids"])
        if good & bad or report.get("error_ids") or report.get("incomplete_ids"):
            raise ValueError("Incomplete SWE-bench evaluation")
        return {key: int(key in good) for key in good | bad}, {}
    initial, retests = {}, {}
    for line in path.read_text().splitlines():
        item = json.loads(line)
        if dataset == "longmem":
            key = item["question_id"]
            score = int(item["autoeval_label"]["label"])
        else:
            if item["dataset"] != dataset or not item["live"]:
                raise ValueError("Unexpected dataset or scripted answer")
            key = (item["sequence"], item["query_id"])
            score = item["reward" if dataset == "arena" else "tokenF1"]
        group = retests if item.get("retest") else initial
        if key in group or not 0 <= score <= 1:
            raise ValueError(f"Invalid or repeated score for {key}")
        group[key] = score
    return initial, retests


def difference(after, before):
    if after.keys() != before.keys():
        raise ValueError("Different question sets")
    return mean(after[k] - before[k] for k in before)


def summary(initial, retests, baseline=None):
    result = dict(questions=len(initial), meanScore=mean(initial.values()))
    if retests:
        result["retentionChange"] = difference(retests, initial)
        correct = [k for k, score in initial.items() if score == 1]
        result["lostFullCredit"] = sum(retests[k] < 1 for k in correct)
        result["initialFullCredit"] = len(correct)
    if baseline is not None:
        result["pairedChange"] = difference(initial, baseline)
    return result


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("dataset", choices=("swe", "longmem", "arena", "agent_memory"))
    parser.add_argument("scores", type=Path)
    parser.add_argument("--baseline", type=Path)
    args = parser.parse_args()
    baseline = scores(args.dataset, args.baseline)[0] if args.baseline else None
    print(json.dumps(summary(*scores(args.dataset, args.scores), baseline), indent=2))
