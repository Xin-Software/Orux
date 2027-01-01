import tempfile
import threading
import unittest
from pathlib import Path

from episodes import Transcript, size


class TestArchive(unittest.TestCase):
    def setUp(self):
        root = tempfile.TemporaryDirectory()
        self.addCleanup(root.cleanup)
        self.path = Path(root.name)/"db"

    def test_tree(self):
        t = Transcript(self.path, "extract", None, budget=1100)
        keys = []
        for i in range(24):
            keys.append(t.append("a", f"work item {i}", [{"name":"probe", "result":"x"*210}], "ok"))
            view = t.view("a","task")
            view.pop("memoryIndex")
            self.assertLessEqual(size(view),1100)
        self.assertGreater(t.metrics()["depth"], 2)
        t.compact("a", close=True)
        t = Transcript(self.path, "extract", None)
        self.assertFalse(t.view("b", "work")["recent"])
        found = []
        for card in t.view("a","work")["compacted"]:
            after = 0
            while True:
                page = t.restore(card["id"], after)
                found.extend(x["id"] for x in page["turns"])
                after = page["nextAfter"]
                if not after:
                    break
        self.assertEqual(found, keys)
        self.assertEqual(t.read(keys[0])["tools"][0]["result"], "x"*210)
        self.assertEqual(t.read(keys[0])["links"][0]["relationship"],"partOf")
        self.assertIn("error", t.restore(-1))

    def test_async(self):
        start, release = threading.Event(), threading.Event()
        def learn(task, evidence):
            start.set()
            release.wait(4)
            return "Use blue for deployment."
        with Transcript(self.path,"extract",learn,frequency=.05) as t:
            t.append("a","Use blue",[],"ok")
            t.compact("a", True)
            self.assertTrue(start.wait(2))
            try:
                key = t.append("a","Another task",[],"new")
                self.assertEqual(t.read(key)["reply"],"new")
                self.assertEqual(t.metrics()["pending"],1)
            finally:
                release.set()
        t = Transcript(self.path,"extract",learn,frequency=.05)
        t.process("knowledge")
        self.assertEqual(t.metrics()["nodes"]["knowledge"],1)
        item = t.search("deployment")[0]
        self.assertEqual(item["links"][0]["relationship"], "derivedFrom")
        self.assertEqual(t.restore(item["id"])["turns"][0]["message"], "Use blue")

    def test_recover_jobs(self):
        t = Transcript(self.path, "background", None, frequency=5)
        t.append("a","Important fact",[],"yes")
        t.compact("a", True)
        t = Transcript(self.path, "background", lambda task, data: "summary" if task=="summary" else "NONE",
                       frequency=5)
        t.process("knowledge")
        self.assertEqual(t.metrics()["pending"],2)
        t.process("summary")
        t.process("knowledge")
        self.assertEqual(t.metrics()["pending"],0)
        self.assertNotIn("knowledge", t.metrics()["nodes"])
        self.assertEqual(t.view("a","")["compacted"][0]["summary"],"summary")

    def test_retention(self):
        t = Transcript(self.path,"foreground",lambda *_: "short")
        for i in range(10):
            t.append("a","discuss new topic "+str(i),[],"ok")
        self.assertEqual(len(t.view("a","")["recent"]),10)
        t.append("a","x"*5000,[],"done")
        view = t.view("a","")
        self.assertTrue(view["compacted"])
        self.assertEqual(t.metrics()["pending"],0)
        self.assertTrue(all(c["summary"]=="short" for c in view["compacted"]))


if __name__ == "__main__":
    unittest.main()
