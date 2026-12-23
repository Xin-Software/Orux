"""Regression checks for the live evaluator. No provider or shell needed."""
from developer_continuity import Probe, REVIEW
import json


def proposal(command):
    return dict(function=dict(name="shell", arguments=json.dumps(dict(command=command))))


if __name__ == "__main__":
    probe = Probe(True)
    probe.step = "review"
    probe.observe_shell([proposal(REVIEW), proposal(REVIEW)])
    probe.step = "topic0"
    probe.observe_shell([proposal("pwd"), dict(function=dict(name="shell", arguments="{"))])
    assert [c["kind"] for c in probe.commands] == ["requested", "repeat", "extra", "invalid"]
    assert "pwd" not in json.dumps(probe.commands)
