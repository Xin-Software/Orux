"""Check repeatable work and space bounds. Keep timings for diagnosis only."""
import json
import os
import shutil
import sys
import tempfile
from pathlib import Path
from statistics import median

import context_performance
import context_queue_performance
import execution_records_benchmark
import workflow_storage_benchmark


def check(folder):
    context, queue, storage, records = (
        json.loads((folder / f"{name}.json").read_text())
        for name in ("context", "queue", "storage", "records")
    )
    assert len(context) == 50 and len(queue) == 25 and len(records) == 48
    assert queue[-1]["kind"] == "idle" and len(storage) == 12
    for sample in context + queue[:-1]:
        assert sample["usage"]["calls"] == 1 and sample["usage"]["unsettled"] == 0
    cases = [case for case in storage if "samples" in case]
    expected = {(parallel, count, size) for parallel, counts in [(False, [8]), (True, [2, 4, 8])]
                for count in counts for size in (64, 4096)}
    assert expected <= {(c["parallel"], c["count"], c["payloadBytes"]) for c in cases}
    assert all(len(case["samples"]) == 4 for case in cases)
    for sample in records:
        expected_count = sample["count"] + (4 if sample["parallel"] else 2)
        assert sample["storage"]["activity_occurrences"] == expected_count * (sample["iteration"] + 1)
    metrics = {
        "contextCheckpointBytes": max(s["storage"]["nativeStateBytes"] for s in context),
        "queueMedianWriteCalls": median(s["counters"]["writeCalls"] for s in queue[:-1] if s["iteration"]),
        "workflowCheckpointBytes": max(s["workflowStateBytes"] for c in cases for s in c["samples"]),
        "recordDatabaseBytes": max(sum(s["storage"][name + ".dbAllocatedBytes"]
                                       for name in ("orux", "elsa")) for s in records),
    }
    limits = dict(contextCheckpointBytes=16384, queueMedianWriteCalls=600,
                  workflowCheckpointBytes=8192, recordDatabaseBytes=3670016)
    print(json.dumps({"observed": metrics, "limits": limits}), flush=True)
    for name, value in metrics.items():
        assert value <= limits[name], (name, value, limits[name])


def run(service, ai, folder):
    context_performance.run(ai, folder / "context.json")
    os.environ["CONTEXT_THROTTLES"] = "0"
    context_queue_performance.run(ai, folder / "queue.json")
    cases = workflow_storage_benchmark.run(service)
    (folder / "storage.json").write_text(json.dumps(cases, indent=2))
    with tempfile.TemporaryDirectory() as tmp:
        work = Path(tmp) / "records"
        try:
            execution_records_benchmark.run(None, service, work)
        finally:
            if (work / "samples.json").exists():
                shutil.copyfile(work / "samples.json", folder / "records.json")
    check(folder)


if __name__ == "__main__":
    run(*(Path(arg).resolve() for arg in sys.argv[1:]))
