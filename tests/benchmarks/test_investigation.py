import json
from pathlib import Path
from tempfile import TemporaryDirectory
import sqlite3
import unittest

from frozen_diagnostics import active
from investigation import ARMS, Index, Session, cases, plan


class InvestigationTests(unittest.TestCase):
    def setUp(self):
        root = TemporaryDirectory()
        self.addCleanup(root.cleanup)
        graph, redirects = active("luna",602,64)
        graph = {k:{"Created":0,"Protected":False,**n} for k,n in graph.items()}
        path = Path(root.name)
        db = sqlite3.connect(path/"orux.db")
        with db:
            db.execute("CREATE TABLE graph_nodes(id,redirect)")
            db.execute("CREATE VIRTUAL TABLE graph_search USING fts5(title,description,content)")
            for k,n in graph.items():
                db.execute("INSERT INTO graph_nodes VALUES(?,NULL)",(k,))
                db.execute("INSERT INTO graph_search VALUES(?,?,?)",
                           tuple(n["Body"][i] for i in ("Title","Description","Content")))
        db.close()
        self.index = Index(path,graph,redirects,lambda ts:([[int("Tern" in t),1] for t in ts],len(ts)))

    def test_paging(self):
        s = Session(self.index,"pages")
        first = s.call("search_memory",'{"query":"Larch"}')
        self.assertEqual(first["nextCursor"],3)
        second = s.call("search_memory",'{"query":"Larch","cursor":3}')
        self.assertTrue(all(not d["previouslyOpened"] for d in second["documents"]))
        key = first["documents"][0]["id"]
        self.assertTrue(s.call("open_memory",json.dumps(dict(id=key)))["documents"][0]["previouslyOpened"])
        self.assertFalse(Session(self.index,"pages").seen)

    def test_batch(self):
        s = Session(self.index,"batch")
        res = s.call("batch_search",'{"queries":["Tern","Tern","Replayer"]}')
        self.assertEqual(len(s.seen),3)
        self.assertEqual(len(res["documents"]),3)
        self.assertIn("error",s.call("batch_search",'{"queries":[]}'))

    def test_rank(self):
        for mode in ARMS:
            s = Session(self.index,mode)
            s.call("search_memory",'{"query":"Tern"}')
            self.assertIn("m37",s.seen)
            self.assertEqual(bool(s.tokens),mode in ("semantic","hybrid"))
            self.assertFalse(s.call("open_memory",'{"id":"m120"}')["documents"])

    def test_labels(self):
        for seed in (601,602,603):
            for p in (64,128):
                tasks = cases(seed,p)
                self.assertEqual(len(set(plan(seed,p))),132)
                self.assertEqual(tasks["deploy"][1],tasks["retry"][1])
                self.assertNotIn(tasks["retry"][1],tasks["retry"][0])
                self.assertEqual(tasks["reuse"][1],tasks["rationale"][1])


if __name__=="__main__":
    unittest.main()
