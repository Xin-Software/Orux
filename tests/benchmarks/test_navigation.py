import json
import unittest

from frozen_diagnostics import active
from navigation import Navigation, adjacency, controlled, distance, fingerprint_bodies, original, provenance, structure


class NavigationTests(unittest.TestCase):
    def test_scope(self):
        for worker in ("luna","sol"):
            for seed in (601,602,603):
                for point in (64,128):
                    graph,d = active(worker,seed,point)
                    before = fingerprint_bodies(graph)
                    base = original(graph,d)
                    rich = base+controlled(point,d)+provenance(graph,d,{})
                    self.assertLess(structure(graph,rich)["isolated"],structure(graph,base)["isolated"])
                    self.assertEqual(before,fingerprint_bodies(graph))

    def test_reverse_and_cycles(self):
        graph,_ = active("luna",602,64)
        edges = [("m37","m44","policy"),("m44","m42","evidence")]
        self.assertEqual(distance(adjacency(graph,edges,False),["m42"]),{"m42":0})
        adj = adjacency(graph,edges)
        self.assertEqual(distance(adj,["m42"])["m37"],2)
        session = Navigation(None,graph,adj,["m42"],"only")
        first = session.call("read_memory",'{"ids":["m42"]}')
        self.assertEqual(first["documents"][0]["links"][0]["direction"],"in")
        self.assertEqual([t["name"] for t in session.tools()],["read_memory"])
        self.assertIn("error",session.call("search_memory",'{"query":"Tern"}'))
        self.assertIn("error",session.call("read_memory",'{"ids":["m37"]}'))
        res = session.call("read_memory",'{"ids":["m44","m42"]}')
        self.assertEqual(res["alreadyInContext"],["m42"])
        self.assertEqual(session.trace[-1]["via"],{"m44":"m42"})
        self.assertEqual(len(res["documents"]),1)
        self.assertTrue(res["documents"][0]["links"][1]["visited"])

    def test_multi_read(self):
        graph,_ = active("luna",602,64)
        nav = Navigation(None,graph,adjacency(graph,[]),["m42","m44"],"free")
        result = nav.call("read_memory",json.dumps(dict(ids=["m42","m44","m44"])))
        self.assertEqual(len(result["documents"]),2)

    def test_provenance(self):
        g,d = active("sol",602,128)
        self.assertTrue(all(k in g and v in g and k!=v for k,v,_ in provenance(g,d,{"m44":["m42"]})))


if __name__=="__main__":
    unittest.main()
