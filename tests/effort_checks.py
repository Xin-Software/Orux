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
            if turn["origin"] == "again" and "progress" not in replies:
                return call("progress")
            if turn["origin"] == "success":
                self.unretained = turn
            return dict(content="Done")
        if turn["eventId"] == "success":
            if "shell" not in replies:
                return call("shell", command="python3 pack.py z123")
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
        installed = api("brain/discovery-install")
        assert installed["paused"] and installed["intake"] == "automatic"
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
        assert probe.metadata["work"]["similar"] is None
        sample = probe.metadata["again"]["similar"]
        assert sample["experiences"] == 1 and sample["commands"] == 2, sample
        assert sample["commandSuccessRate"] == 0.5, sample
        assert sample["meanInputTokens"] == 40 + surcharge and sample["meanOutputTokens"] == 24
        assert sample.get("tokenVariation") is None
        assert not probe.comparisons_seen and not probe.effort_seen
        success = observe(api, probe, "success", "z123", 3, directory, None)
        assert success["exits"] == [0] and success["tools"] == ["shell"], success
        api("brain/discovery-control", action="resume")
        until(lambda: sum(i["state"] == "done" for i in api("brain/discovery")["items"]) == 3)
        assert not probe.unretained.get("message") and not probe.unretained.get("reply")
        assert probe.unretained["originEffort"]["commands"] == 1
        assert probe.unretained["observation"]
        key, = [k for k, v in probe.seen.items() if v["origin"] == "again"]
        assert probe.effort_seen == {key: 1}, probe.effort_seen
        comparison = probe.comparisons_seen[key]
        assert comparison["historicalExpectation"] == sample, comparison
        assert comparison["requests"] == 1, comparison
        assert comparison["medianInputTokens"] == 40 + surcharge
        assert comparison["medianOutputTokens"] == 24
        assert comparison["medianRequests"] == 4 and comparison["medianCommands"] == 2
        assert comparison["runsWithNonzeroExit"] == 1
        assert comparison["medianNonzeroTokens"] == 64 + surcharge, comparison
    assert sum(t["inputs"] + t["outputs"] for t in totals(path)) == 224 + 2 * surcharge


class CueProbe(ReceiptProbe):
    def answer(self, request, turn, replies):
        if turn["stage"] == "discovery" and "encode" not in replies:
            self.local.usage = dict(input_tokens=10, output_tokens=6)
            return call("encode", name="orux.cue", version=1, payload=dict(
                associations=["Zephyr package"], scope="Zephyr",
                cue="Profile z123 succeeded after automatic selection failed."))
        return super().answer(request, turn, replies)


def check_citation(path):
    probe = CueProbe(0)
    with service(path, "host", probe, True, role=SHARED, template=None,
                 window=32768, policy=POLICY) as (api, directory):
        api("brain/discovery-install")
        observe(api, probe, "work", "z123", 1, directory, None)
        api("brain/discovery-control", action="resume")
        until(lambda: api("brain/discovery")["items"][0]["state"] == "done")
        assert not probe.errors, probe.errors
        assert any("orux.cue" in t.get("result", "") for t in probe.trace), probe.trace[-1]
    with service(path, "host", probe, False, role=SHARED, template=None,
                 window=32768, policy=POLICY) as (api, directory):
        api("brain/discovery-control", action="pause")
        observe(api, probe, "success", "z123", 2, directory, None)
        metadata = probe.metadata["success"]
        assert metadata["similar"] is None, metadata
        cue, = metadata["reminders"]
        assert "z123" in cue["cue"]
        sample = cue["citedExperience"]
        assert sample["experiences"] == 1 and sample["commandSuccessRate"] == 0.5
        assert sample["meanInputTokens"] == 40 and sample["meanOutputTokens"] == 24
        assert sample.get("timeVariation") is None


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        check_citation(Path(folder))
    for extra in (0, 1_000_000):
        with tempfile.TemporaryDirectory() as folder:
            check(Path(folder), extra)
