"""Verify test-only token accounting and delivery to Discovery without paid inference."""
from pathlib import Path
import tempfile

from autonomous import call
from discovery import until
from effort_evaluation import Meter, POLICY, totals
from full_brain import observe
from learning_loop import service
from procedural_learning import SHARED


class ReceiptProbe(Meter):
    def answer(self, request, turn, replies):
        self.local.usage = dict(input_tokens=10, output_tokens=6)
        if turn["stage"] == "discovery":
            return dict(content="Done")
        if "attend" not in replies:
            return call("attend", contextId="work")
        if "shell" not in replies:
            return call("shell", command="python3 pack.py auto")
        if replies["shell"]["exitCode"] == 3:
            return call("shell", command="python3 pack.py z123")
        return dict(content="Done")


def check(path, surcharge):
    probe = ReceiptProbe(surcharge)
    with service(path, "host", probe, True, role=SHARED, template=None,
                 window=32768, policy=POLICY) as (api, directory):
        api("brain/discovery-install", intake="automatic")
        job = observe(api, probe, "work", "z123", 1, directory, None)
        assert job["exits"] == [3, 0], job
        assert len(probe.failures) == 1
        assert api("brain/budget")["usedTokens"] == 64 + surcharge
        api("brain/discovery-control", action="resume")
        until(lambda: api("brain/discovery")["items"][0]["state"] == "done")
        effort, = [v["effort"] for v in probe.seen.values() if v["origin"] == "work"]
        assert effort["commands"] == 2 and effort["nonzeroExits"] == 1, effort
        assert effort["afterFirstFailureTokens"] == 32 + surcharge, effort
        assert effort["inputTokens"] == 40 + surcharge and effort["outputTokens"] == 24
        api("brain/discovery-control", action="pause")
        repeat = observe(api, probe, "again", "z123", 2, directory, None)
        assert repeat["exits"] == [3, 0], repeat
        comparison = probe.comparisons_seen["again"]
        assert comparison["medianInputTokens"] == 40 + surcharge
        assert comparison["medianOutputTokens"] == 24
        assert comparison["medianRequests"] == 4 and comparison["medianCommands"] == 2
        assert comparison["runsWithNonzeroExit"] == 1
        assert comparison["medianNonzeroTokens"] == 64 + surcharge, comparison
    assert sum(t["inputs"] + t["outputs"] for t in totals(path)) == 144 + 2 * surcharge


if __name__ == "__main__":
    for extra in (0, 1_000_000):
        with tempfile.TemporaryDirectory() as folder:
            check(Path(folder), extra)
