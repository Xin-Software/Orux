"""Offline checks for the handover scorer. No Host or model credentials required."""
from itertools import product
import unittest

from evolution_cases import CASES, CHECKPOINTS, SEEDS, scenario
from evolution_report import MODELS, POINTS, WORKERS, graph, validate


def example():
    for worker,seed in product(WORKERS,SEEDS):
        _, questions = scenario(seed)
        for point in POINTS:
            key = dict(worker=worker, seed=seed, point=point)
            if worker!="none":
                events=[f"train-{i}" for i in range(point-8,point)]
                yield dict(**key,kind="window",tokens=2,view=dict(events=events))
            yield dict(**key,kind="snapshot",current={},versions=0,digest="copy")
            if point not in CHECKPOINTS:
                continue
            arms=["experience"] if worker=="none" else ["linked","independent"]
            for arm,model,case in product(arms,MODELS,CASES):
                expected=questions[point][case][1]
                yield dict(**key,kind="trial",arm=arm,model=model,case=case,snapshot="one",
                           digest="copy",expected=expected,answer=expected,correct=True,
                           steps=[],tools={},reads=[],tokens=1)


class EvolutionChecks(unittest.TestCase):
    def test_cycle_and_orphan(self):
        def node(title, *targets):
            return dict(payload=dict(title=title),sources=["train-0"],
                        links=[dict(id=t,kind="supports") for t in targets])
        stats=graph({"a":node("One","b"),"b":node("Two","c"),
                     "c":node("Three","a"),"d":node("One","missing")})
        self.assertEqual((stats["depth"],stats["largest"],stats["isolated"]),(2,3,1))
        self.assertEqual((stats["repeatedTitles"],stats["duplicatePayloads"]),(1,1))
        self.assertEqual((stats["coverage"],stats["missing"]),(1,1))
        self.assertEqual(graph({})["depth"],0)

    def test_matrix(self):
        rows=list(example())
        self.assertEqual(sum(r["kind"]=="trial" for r in rows),720)
        validate(rows)
        for bad in (rows[:-1],rows+[rows[0]],rows[:-1]+[dict(rows[-1],snapshot="other")],
                    rows[:-1]+[dict(rows[-1],answer="bad")]):
            with self.assertRaises(ValueError):
                validate(bad)

    def test_scenario(self):
        for seed in SEEDS:
            history,tests=scenario(seed)
            self.assertEqual(len(history),96)
            for point in CHECKPOINTS:
                current=tests[point]
                self.assertEqual(set(current),set(CASES))
                self.assertIn("port="+current["probe"][1],history[point-15][1])
                self.assertIn(current["current"][1],history[point-14][0])
                self.assertIn(current["rationale"][1],history[point-23][0])
                self.assertIn(current["history"][1],history[1][0])


if __name__=="__main__":
    unittest.main()
