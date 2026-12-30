"""Score observable results independently of the original mechanism checks."""
import json
import os
from pathlib import Path
import sys


def continuity(report):
    checks = report["checks"]
    required = ["referenceAnswer", "verifyAnswer", "verified", "delegated", "delivery", "once", "route"]
    if report.get("unprompted") or "beyond" in report["states"]:
        required.append("beyondCurrentOnly")
    if not report.get("unprompted"):
        required.extend(["returnCurrentOnly", "laterCurrentOnly"])
    return {**{k: checks.get(k, False) for k in required},
            "settled": bool(report["states"]) and all(v == "handled" for k, v in report["states"].items() if k != "completion")}


def score(name, report):
    mechanism = dict(report.get("stages", report.get("checks", {})))
    if name == "developer_continuity":
        return continuity(report), mechanism
    if name == "learning_loop":
        attempts = report["actions"]
        mechanism.update(recallMissed=report["recallMissed"], forecast=bool(report["forecast"]),
                         retrieved=bool(report["recall"].get("documents")))
        events = {k: [a["exit"] for a in attempts.get(k, [])]
                  for k in ("first", "second", "later", "change")}
        settled = True  # job() requires handled receipts before returning.
    elif name in ("autonomous", "delayed_learning"):
        keys = ["first", "later", "change", "verify"]
        if name == "autonomous":
            keys.append("second")
        records = report["events"]
        events = {k: [a["exit"] for a in records[k]["actions"]] for k in keys}
        settled = all(records[k]["state"] == "handled" for k in keys)
        for key in keys:
            for field in ("retrieved", "primed", "delivered"):
                mechanism[key + "_" + field] = records[key][field]
    else:
        keys = {"application": ["application"], "formation": ["first", "second", "verify"],
                "adaptation": ["change", "verify"]}[name]
        events = {k: report[k]["exits"] for k in keys}
        settled = all(report[k]["state"] == "handled" for k in keys)
        for key in keys:
            for field in ("retrieved", "relevantCue", "seedVisible"):
                mechanism[key + "_" + field] = report[key][field]
    outcomes = {"settled": settled}
    for key, exits in events.items():
        outcomes[key + "_success"] = exits[-1:] == [0]
        if key in ("later", "verify", "application"):
            outcomes[key + "_first"] = exits[:1] == [0]
        mechanism[key + "_exits"] = exits
    if "control" in report and isinstance(report["control"], list):
        mechanism["control_exits"] = [a["exit"] for a in report["control"]]
    return outcomes, mechanism


def error_kinds(errors):
    """Keep categories only. Never copy generated text or fixture arguments."""
    if not errors:
        return []
    if isinstance(errors, dict):
        return list(errors)
    kinds = []
    for item in errors:
        if isinstance(item, dict):
            kinds.append("fixture_restriction" if item.get("rejected") else item.get("kind", "unknown"))
        elif isinstance(item, str) and item in ("KeyError", "TypeError", "ValueError", "JSONDecodeError"):
            kinds.append("invalid_output")
        else:
            kinds.append("unknown")
    return kinds


def summarise(name, report, status):
    control = report.get("baseline")
    kinds = error_kinds(report.get("errors") or report.get("failures"))
    if isinstance(control, dict):
        kinds.extend(error_kinds(control.get("errors")))
    invalid = set(kinds) - {"fixture_restriction", "settlement", "invalid_output"}
    valid = not invalid and not report.get("failure") and status in (0, 1)
    if name == "developer_continuity":
        valid &= report.get("checks", {}).get("cacheReconciles", False)
        valid &= not (status and all(report.get("behaviour", {}).values()))
    else:
        valid &= report.get("passed") == (status == 0)
    result = dict(scenario=name, model=os.environ["MODEL"], profile=os.environ["PROFILE"],
                  revision=os.environ["GITHUB_SHA"], workflow=report.get("foreground", report.get("version")),
                  discovery=report.get("discoveryVersion") or (report.get("discovery")
                      if isinstance(report.get("discovery"), str) else None),
                  input=report.get("inputTokens", report.get("input")),
                  output=report.get("outputTokens", report.get("output")),
                  seconds=int(os.environ["ELAPSED"]), originalExit=status,
                  failure=report.get("failure"), infrastructure="failed", behaviour=None)
    if name == "developer_continuity":
        for field in ("input", "output"):
            result[field] = sum(row.get(field) or 0 for row in report.get("calls", []))
    result["configuration"] = dict(reasoning="low", maxOutput=768,
                                   template="sequential" if name == "learning_loop" else "default",
                                   window=32768 if name in ("application", "formation", "adaptation", "developer_continuity") else 8192)
    result["diagnostics"] = sorted(set(kinds))
    if invalid and not result["failure"]:
        result["failure"] = "ProbeError"
    if not valid or not result["workflow"] or report.get("profile") != result["profile"] or report.get("model") != result["model"]:
        return result
    outcomes, mechanism = score(name, report)
    if kinds:
        outcomes["validInteractions"] = False
    result.update(infrastructure="passed", behaviour=all(outcomes.values()),
                  outcomes=outcomes, mechanism=mechanism)
    return result


if __name__ == "__main__":
    scenario, filename, status = sys.argv[1:]
    try:
        data = json.loads(Path(filename).read_text())
    except json.JSONDecodeError:
        data = dict(failure="MissingOrInvalidReport")
    summary = summarise(scenario, data, int(status))
    Path("result.json").write_text(json.dumps(summary))
    print("BASELINE", json.dumps(summary))
    sys.exit(0 if summary["behaviour"] and status == "0" else 1)
