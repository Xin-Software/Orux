"""Validate the planning fixture, copied allowance, tool delivery and SQL checks offline."""
from pathlib import Path
import tempfile
from unittest.mock import patch

from estimation_evaluation import complete, experiment, valid_sql
from effort_evaluation import Meter


class Check(Meter):
    def answer(self, request, turn, replies):
        self.local.usage = dict(input_tokens=10, output_tokens=6)
        return dict(content="Done")


def verify():
    for key, query in {
        "A": "SELECT team,count(*) FROM tickets1 WHERE status='open' GROUP BY team ORDER BY team",
        "B": "SELECT team,max(hours) FROM tickets1 WHERE status='closed' GROUP BY team ORDER BY team",
        "C": "SELECT team,sum(CASE status WHEN 'open' THEN 1 ELSE -1 END) FROM tickets1 GROUP BY team ORDER BY team",
    }.items():
        assert valid_sql(query, key, 1)
        assert not valid_sql(query, key, 2)
        assert not valid_sql("SELECT 1", key, 1)
    report = {}
    with tempfile.TemporaryDirectory() as folder, patch("estimation_evaluation.Meter", Check):
        experiment(Path(folder), report)
    for phase in ("unprompted", "explicit", "blind"):
        decision = report[phase]
        assert decision["remainingBefore"] == 80 and decision["tokens"] == 16, decision
    assert all(job["comparison"] is None for job in report["warmup"])
    assert sum(len(jobs) for jobs in report["measurement"].values()) == 7
    assert complete(report)
    report["measurement"]["B"][1]["state"] = "uncertain"
    assert not complete(report)


if __name__ == "__main__":
    verify()
