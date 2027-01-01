"""Reject unpaired answers and broken redirects before reporting results."""
from itertools import product
import unittest

from graph_report import MODELS, POINTS, SEEDS, WORKERS, cold, history, target, verify


def fixture():
    for worker,seed in product(WORKERS,SEEDS):
        base=dict(worker=worker,seed=seed)
        _,questions=history(seed)
        for point in range(8,129,8):
            yield dict(**base,kind="snapshot",point=point)
            if worker!="none":
                yield dict(**base,kind="window",point=point,tokens=1,
                           events=[f"train-{i}" for i in range(point-8,point)])
        groups={p:(questions[p],("retained","forget")) for p in POINTS}
        if worker=="none":
            groups={p:(questions[p],("unmanaged","managed-history")) for p in POINTS}
            groups[0]=(cold(seed),("managed-cold","orux-cold"))
        for point,(tasks,arms) in groups.items():
            for model,arm,case in product(MODELS,arms,tasks):
                answer=tasks[case][1]
                yield dict(**base,kind="trial",tokens=1,point=point,arm=arm,model=model,
                           case=case,expected=answer,answer=answer,correct=True,snapshot="fixed")


class GraphReportTests(unittest.TestCase):
    def test_redirects(self):
        self.assertEqual(target("a",{"a":"b","b":"c"}),"c")
        with self.assertRaises(ValueError):
            target("a",{"a":"b","b":"a"})

    def test_matched(self):
        rows=list(fixture())
        self.assertEqual(sum(r["kind"]=="trial" for r in rows),696)
        verify(rows)
        for bad in (rows[:-1],rows+[rows[-1]],rows[:-1]+[dict(rows[-1],snapshot="changed")],
                    rows[:-1]+[dict(rows[-1],answer="incorrect")]):
            with self.assertRaises(ValueError):
                verify(bad)


if __name__=="__main__":
    unittest.main()
