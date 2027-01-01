import json
from pathlib import Path
import subprocess
import sys
from types import SimpleNamespace
import unittest
from unittest.mock import Mock, patch

import gym_run
import managed
import runner
from sequences import parts, agent_memory, arena, f1, longmem, prediction, swe
from report import collect, paired_probability, summaries
from sequence_report import summary


class PublicTests(unittest.TestCase):
    def test_runner_exports_choices_when_imported_as_a_package(self):
        output = subprocess.check_output([
            sys.executable, "-E", "-c",
            "import json; from tests.benchmarks.runner import ARMS, MODELS; print(json.dumps([ARMS, MODELS]))",
        ], cwd=Path(__file__).resolve().parents[2])
        self.assertEqual(json.loads(output), [list(runner.ARMS), list(runner.MODELS)])

    def test_report_reads_archived_trials_without_installed_packages(self):
        directory = Path(__file__).resolve().parent
        log = directory.parents[1] / "benchmarks/reasoning-gym/2026-12-30-automatic/quick.log"
        output = subprocess.check_output([
            sys.executable, "-E", "-S", str(directory / "report.py"), str(log),
            "--arms", "managed", "fresh",
        ])
        rows = json.loads(output)
        self.assertEqual({row["reference"] for row in rows}, {"managed"})
        self.assertEqual({(row["model"], row["arm"]): row["solved"] for row in rows}, {
            ("gpt-6-luna", "managed"): 22, ("gpt-6-luna", "fresh"): 15,
            ("gpt-6-sol", "managed"): 20, ("gpt-6-sol", "fresh"): 21,
        })

    def test_official_reference_and_blank_scores(self):
        for family in gym_run.FAMILIES:
            for _, entry, data in gym_run.cases(family, "quick"):
                self.assertEqual(1, gym_run.grade(data, entry, entry["answer"]))
                self.assertEqual(0, gym_run.grade(data, entry, ""))

    def test_long_unicode_session(self):
        original = "abc🌟" * 5000
        chunks = list(parts(original))
        self.assertTrue(all(len(c.encode()) <= 8192 for c in chunks))
        self.assertEqual(original, "".join(c.split("\n", 1)[1] for c in chunks))

    def test_history_is_sorted_and_labels_are_private(self):
        data = dict(question_id="q", question="When?", question_date="now",
                    haystack_sessions=[[dict(role="user", content=s, has_answer=True)] for s in ("B", "A")],
                    haystack_dates=["2", "1"], answer="secret")
        (_, events), = longmem([data])
        self.assertEqual([x[1] for x in events], ["1\nuser: A", "2\nuser: B", "now\nWhen?"])
        self.assertNotIn("secret", str(events))

    def test_arena_judge_only(self):
        (_, events), = arena([dict(id="a", backgrounds=["b"], questions=["q"], answers=["gold"])])
        (key, prompt, ref), = events
        self.assertNotIn("gold", prompt)
        env = Mock()
        env.step.return_value = dict(reward=1)
        row = prediction(SimpleNamespace(dataset="arena"), key, "guess", ref, env, {})
        self.assertEqual(env.step.call_args.kwargs["ground_truth"], "gold")
        self.assertEqual(row["reward"], 1)
        self.assertNotIn("gold", str(row))

    def test_agent_memory_session_boundary(self):
        data = dict(sample_id="a", conversation=dict(session_1_date_time="day", session_1=[]),
                    qa=[dict(where=i, answer=["gold"], question=str(i)) for i in (None, 1, 2)])
        (_, events), = agent_memory([data])
        self.assertEqual([e[0] for e in events], [None, 1])
        self.assertAlmostEqual(f1("One two", ["three", "two"]), 2 / 3)

    def test_swe_prompt_excludes_solution(self):
        task = dict(metadata=dict(instance_id="x", base_commit="base"),
                    task=dict(problem_statement="Fix"), evaluation=dict(patch="secret"))
        (_, events), = swe(dict(sequences=[dict(repo="repo", id=1, tasks=[task])]))
        self.assertNotIn("secret", str(events))
        self.assertIn("base", events[0][1])

    @patch("runner.forward")
    def test_shell_never_reaches_host(self, forward):
        probe = runner.Relay(True)
        forward.return_value = dict(usage={}, status="completed", output=[
            dict(type="function_call", call_id="x", name="shell", arguments="{}")])
        response = probe.chat(dict(messages=[], tools=[dict(function=dict(name=n)) for n in ("shell", "recall")]))
        self.assertNotIn("tool_calls", response)
        body = forward.call_args.args[0]
        self.assertEqual([t["name"] for t in body["tools"]], ["recall"])
        self.assertNotIn("max_output_tokens", body)
        self.assertRaises(ValueError, probe.check)

    @patch("runner.response", return_value=dict(state="failed", reason="private"))
    def test_failed_answer_is_recorded(self, response):
        probe = runner.Relay(False)
        response.side_effect = lambda *args: probe.usage.append({}) or response.return_value
        row = {}
        self.assertEqual(runner.ask((probe, Mock()), "fresh", "test", 0, row), "")
        self.assertEqual(row["failure"], "unhandled")

    def test_unequal_sequences_and_forgetting(self):
        initial = {"x": 1, "y": 0}
        result = summary(initial, {"x": 0, "y": 1}, {"x": 0, "y": 0})
        self.assertEqual(result["retentionChange"], 0)
        self.assertEqual(result["lostFullCredit"], 1)
        self.assertEqual(result["pairedChange"], .5)
        self.assertRaises(ValueError, summary, initial, {"x": 1})

    def test_exact_paired_probability(self):
        self.assertEqual(paired_probability(0, 0), 1)
        self.assertEqual(paired_probability(0, 6), 1 / 32)
        self.assertEqual(paired_probability(4, 4), 1)

    @patch("runner.forward")
    def test_automatic_length_for_direct_and_review(self, forward):
        reply = managed.completed(runner.MODEL.model, dict(content="ok"))
        reply["usage"] = dict(input_tokens=20, output_tokens=1200, total_tokens=1220)
        forward.return_value = reply
        for arm in ("direct", "review"):
            row = {}
            with runner.session(arm, True) as state:
                self.assertEqual(runner.ask(state, arm, "task", 0, row), "ok")
            self.assertEqual(row["maxCallOutput"], 1200)
            self.assertEqual(row["outputPolicy"], "automatic")
        self.assertEqual(forward.call_count, 3)
        for call in forward.call_args_list:
            self.assertNotIn("max_output_tokens", call.args[0])

    @patch("runner.forward")
    def test_automatic_managed_body(self, forward):
        agent = managed.Agent(True)
        body = dict(model=runner.MODEL.model, store=False, reasoning=dict(effort="low"))
        agent.send(body)
        forward.assert_called_once_with(body)
        self.assertNotIn("max_output_tokens", forward.call_args.args[0])
        self.assertRaises(ValueError, runner.automatic_response, dict(body, max_output_tokens=768))

    def test_managed_reference(self):
        results = {("m", arm, "test", 0, 0): dict(score=score, tokens=10, calls=1,
                   family="test", index=0, repeat=0, seconds=1)
                   for arm, score in (("direct", 0), ("managed", 1), ("fresh", 0))}
        rows = {r["arm"]: r for r in summaries(results, "managed")}
        self.assertEqual(rows["fresh"]["lost"], 1)
        self.assertIsNone(rows["managed"]["pairedP"])

    def test_managed_rejects_tools_and_previous_responses(self):
        for extra in (dict(tools=[dict(type="function")]), dict(previous_response_id="previous"),
                      dict(max_output_tokens=768)):
            agent = managed.Agent(False)
            agent.send(dict(model=runner.MODEL.model, store=False,
                            reasoning=dict(effort="low"), **extra))
            self.assertIsInstance(agent.error, ValueError)

    def test_paired_reporting(self):
        rows = [dict(index=i, family="test", model="m", profile="quick", seed=454, live=True,
                     promptHash=str(i), referenceHash=str(i), repeat=0, calls=1, tokens=3,
                     seconds=1, score=int(arm == "fresh"), arm=arm, transport="responses")
                for arm in ("direct", "fresh") for i in range(3)]

        def read(data):
            return collect(("RESULT " + json.dumps(r) for r in data), "quick",
                           ["test"], ["direct", "fresh"], ["m"])

        self.assertEqual(list(summaries(read(rows)))[1]["gained"], 3)
        for invalid in (rows[:-1], rows + rows, rows[:-1] + [dict(rows[-1], promptHash="x")],
                        rows[:-1] + [dict(rows[-1], outputPolicy="automatic")],
                        rows[:-1] + [dict(rows[-1], live=False)]):
            self.assertRaises(ValueError, read, invalid)


if __name__ == "__main__":
    unittest.main()
