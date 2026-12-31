import tempfile
from pathlib import Path
import unittest
from windows import Windows


class WindowTests(unittest.TestCase):
    def test_revisions(self):
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory)/"db"
            w = Windows(path)
            def update(old, batch):
                return [dict(key="site",value=batch[-1]["turns"][0]["message"],
                             sources=[r["episode"] for r in batch])]
            for value in ("red","blue"):
                w.archive.append("a",value,[],"ok")
                self.assertFalse(w.consume(update))
                w.archive.compact("a",True)
                w.archive.append("b","also "+value,[],"ok")
                w.archive.compact("b",True)
                self.assertEqual(len(w.window(60)),2)
                with self.assertRaises(ValueError):
                    w.consume(lambda a,b:update(a,b)+[dict(key="extra",value="bad",sources=[-1])])
                self.assertTrue(w.consume(update))
                self.assertFalse(w.consume(update))
                w = Windows(path)
            self.assertEqual(len(w.current()),1)
            self.assertEqual(w.current("site")[0]["value"],"also blue")
            self.assertEqual([f["revision"] for f in w.history("site")],[1,2])
            key = w.history("site")[0]["sources"][0]
            self.assertEqual(w.archive.restore(key)["turns"][0]["message"],"red")

    def test_time(self):
        with tempfile.TemporaryDirectory() as directory:
            w = Windows(Path(directory)/"db")
            for stamp in (1,20):
                key = w.archive.append("c","test",[],"ok")
                w.archive.compact("c",True)
                with w.archive.connection() as db:
                    db.execute("UPDATE stream SET observed=? WHERE id=?",(stamp,key))
            self.assertEqual(len(w.window(5)),1)
            self.assertEqual(len(w.window(30)),2)
            self.assertTrue(w.consume(lambda *_:[],span=5))
            self.assertEqual(len(w.window(30)),1)


if __name__=="__main__":
    unittest.main()
