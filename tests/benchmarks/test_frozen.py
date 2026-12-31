import json
import unittest

from frozen_diagnostics import active
from frozen_rank import archive, cards, rankings, resolve, targets
from horizon_cases import probes
from unified_cases import history

class RetrievalTests(unittest.TestCase):
    def test_references(self):
        for seed in (601,602,603):
            for worker in ("luna","sol"):
                for point in (64,128):
                    graph,redirects = active(worker,seed,point)
                    original = archive(worker,seed,point)[2]
                    for case,(_,expected) in history(seed)[1][point].items():
                        self.assertTrue(set(original[case])<=graph.keys())
                        keys = targets(point,case,redirects)
                        self.assertTrue(set(keys)<=graph.keys())
                        shown = cards(graph,redirects,keys,"oracle")
                        if case not in ("unknown","capacity"):
                            self.assertIn(expected," ".join(v["content"] for v in shown))
                        if case=="unknown":
                            self.assertEqual(shown,[])
                for _,answer,refs in probes(seed).values():
                    for i in refs:
                        self.assertIn(answer,graph[resolve(f"m{i}",redirects)]["Body"]["Content"])

    def test_redirect_cycle(self):
        with self.assertRaises(AssertionError):
            resolve("a",dict(a="b",b="a"))

    def test_budget_and_link(self):
        graph,redirects = active("sol",602,128)
        keys = list(graph)
        for i in range(len(keys)):
            selected = cards(graph,redirects,keys[i:],"expanded")
            self.assertTrue(selected)
            self.assertLessEqual(len(json.dumps(selected).encode()),4096)
            self.assertLessEqual(len(selected),6)
            for row in selected:
                for link in row["links"]:
                    self.assertIn(link["id"],graph)
                    self.assertTrue(link["relationship"])

    def test_orders(self):
        graph,redirects = active("sol",602,128)
        nodes = graph
        dense = list(nodes)
        lexical = list(reversed(dense))[:3]
        result = rankings(nodes,redirects,lexical,dense)
        self.assertEqual(lexical,result["native"])
        self.assertEqual(dense,result["semantic"])
        for method in ("hybrid","temporal","graph"):
            self.assertCountEqual(dense,result[method])


if __name__=="__main__":
    unittest.main()
