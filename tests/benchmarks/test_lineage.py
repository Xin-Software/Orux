"""Exercise evidence diagnostics and paired evaluation without model calls."""
from itertools import product
import unittest

from evolution_cases import CASES, SEEDS, scenario
from evolution_report import MODELS, WORKERS, validate
from lineage_metrics import Retrieval
from lineage_report import audit


def example():
    for worker, seed in product(WORKERS,SEEDS):
        _, tests = scenario(seed, True)
        for point in range(8,129,8):
            key = dict(worker=worker, seed=seed, point=point)
            if worker!="none":
                events = [f"train-{i}" for i in range(point-8,point)]
                yield dict(**key,kind="window",tokens=1,view=dict(events=events))
            if point%32==0:
                for offset, model in zip((4,2),MODELS):
                    yield dict(**key,kind="practice",tokens=1,event=f"train-{point-offset}",model=model)
            yield dict(**key,kind="snapshot",current={},versions=0,digest="copy")
            if point%64:
                continue
            arms = ["experience"] if worker=="none" else ["lineage","direct","preview"]
            for arm,model,case in product(arms,MODELS,CASES):
                expected = tests[point][case][1]
                yield dict(**key,kind="trial",arm=arm,model=model,case=case,snapshot="one",
                           digest="copy",expected=expected,answer=expected,correct=True,
                           steps=[],tools={},reads=[],tokens=1)


class Checks(unittest.TestCase):
    def test_match(self):
        rows = list(example())
        self.assertEqual(sum(r["kind"]=="trial" for r in rows),672)
        validate(rows, True)
        for bad in (rows[:-1], rows+[rows[0]], rows[:-1]+[dict(rows[-1],snapshot="other")]):
            with self.assertRaises(ValueError):
                validate(bad, True)

    def test_evidence(self):
        code = scenario(601,True)[1][32]["history"][1]
        doc = dict(seed=601,kind="memory",point=8,id="a",revision=1,links=[],
                   sources=["train-1"],payload=dict(title=code))
        next_doc = dict(doc,revision=2,point=16,sources=["train-2"],
                        payload=dict(title=code+" 9999 – pool"),links=[dict(id="missing")])
        snap = dict(kind="snapshot",point=128,current={"a":2})
        first, second = audit([doc,next_doc,snap])
        self.assertFalse(first["gaps"])
        self.assertEqual(second["previouslyCited"],[code])
        self.assertEqual(second["newGaps"],["9999"])
        self.assertEqual(second["unseen"],["9999"])
        self.assertEqual(second["dangling"],["missing"])
        self.assertEqual(second["dropped"],["train-1"])
        for bad in (dict(doc,sources=["train-8"]),dict(doc,revision=2),dict(doc,sources=[])):
            with self.assertRaises(ValueError):
                list(audit([bad,next_doc,snap]))

    def test_repeated(self):
        report = Retrieval()
        doc = dict(id="a",revision=1)
        report.add(dict(documents=[dict(doc,open="open:a")]))
        for _ in range(2):
            report.add(dict(documents=[doc],experience=[dict(eventId="train-0")]))
        self.assertEqual(report.stats()["previews"],1)
        self.assertEqual(report.stats()["repeatDocuments"],1)
        self.assertEqual(report.stats()["repeatExperiences"],1)


if __name__=="__main__":
    unittest.main()
