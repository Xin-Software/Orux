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

    from responses_probe import diagnostics
    def fake(method, **kwargs):
        if method == "execution/detail":
            return dict(failure=dict(code="tool_failed", message="private"), resultCase="failure")
        return dict(items=[dict(tool="shell", settled=True, uncertain=False,
                                process=dict(exitCode=3, error="private"))])

    evidence = diagnostics(fake, dict(runId="test", reason="private"))
    assert "private" not in json.dumps(evidence)
    assert evidence["receipts"][0]["exitCode"] == 3 and evidence["failureCode"] == "tool_failed"
