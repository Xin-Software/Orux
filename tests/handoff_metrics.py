"""Score an existing developer continuity summary without sending any model requests."""
import json
from pathlib import Path


def measure(report):
    calls = report["calls"]
    checks = report["checks"]
    assert calls and not report["errors"]
    assert all(isinstance(c.get(key), int) for c in calls for key in ("input", "output", "ms"))
    inputs = sum(c["input"] for c in calls)
    outputs = sum(c["output"] for c in calls)
    discovery = [c for c in calls if c["step"] == "discovery"]
    # Same flat synthetic rates as weekly.py. Input already includes cached tokens.
    return dict(
        initial=report["model"], replacement=report["handoff"], control=report["baseline"],
        calls=len(calls), input=inputs, output=outputs, providerMs=sum(c["ms"] for c in calls),
        discoveryTokens=sum(c["input"] + c["output"] for c in discovery),
        subjectCalls=sum(bool(c.get("subjectInference")) for c in calls),
        priceVersion="fixture-1", simulatedMicroGbp=2 * inputs + 8 * outputs,
        immediate=checks["referenceAnswer"], current=checks["beyondCurrentOnly"],
        stale=report["obsolete"], unrelatedEcho="testing" in report["echoes"],
        verified=checks["verifyAnswer"] and checks["verified"],
        routedOnce=checks["delegated"] and checks["once"] and checks["route"],
        isolated=checks["isolated"], cache=checks["cacheReconciles"],
    )


if __name__ == "__main__":
    import sys
    for name in sys.argv[1:] or ["summary.json"]:
        print(json.dumps(measure(json.loads(Path(name).read_text()))))
