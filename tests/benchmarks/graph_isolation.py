"""Exercise the Host reader during an independent, interrupted SQLite write."""
from contextlib import closing
from pathlib import Path
import sqlite3
import tempfile

from native_graph_smoke import TestReader, ROLE, exchange, service


def check(root):
    meter=TestReader(False)
    def host(fresh=False):
        return service(root,"host",meter,fresh,role=ROLE,window=32768)
    meter.begin("script","foreground")
    with host(True) as (api,work):
        exchange(api,work,meter,"original","first","Larch evidence")
    db=root/"state"/"orux.db"
    with closing(sqlite3.connect(db)) as reader:
        reader.execute("BEGIN")
        assert reader.execute("SELECT count(*) FROM graph_nodes").fetchone()==(1,)
        meter.begin("script","foreground")
        with host() as (api,work):
            exchange(api,work,meter,"committed","second","Larch migration")
        assert reader.execute("SELECT count(*) FROM graph_nodes").fetchone()==(1,)
        reader.rollback()
        assert reader.execute("SELECT count(*) FROM graph_nodes").fetchone()==(2,)
        with closing(sqlite3.connect(db)) as writer:
            writer.execute("BEGIN IMMEDIATE")
            writer.execute("UPDATE graph_nodes SET redirect='m2',retired=1 WHERE id='m1'")
            writer.execute("DELETE FROM graph_search WHERE rowid=(SELECT rowid FROM graph_nodes WHERE id='m1')")
            writer.execute("DELETE FROM graph_versions WHERE id='m1'")
            assert reader.execute("SELECT redirect FROM graph_nodes WHERE id='m1'").fetchone()==(None,)
            # Close without commit, as after an interrupted merge.
    meter.begin("script","foreground")
    meter.script = [("search_memory", dict(query="evidence")), ("read_memory", dict(ids=["m1"]))]
    with host() as (api,work):
        exchange(api,work,meter,"after","probe","Read")
    assert meter.results[0]["cards"][0]["id"] == "m1"
    assert meter.results[1]["documents"][0]["id"] == "m1"
    with closing(sqlite3.connect(db)) as inspect:
        assert inspect.execute("PRAGMA integrity_check").fetchone()==("ok",)
        assert not inspect.execute("PRAGMA foreign_key_check").fetchone()


if __name__=="__main__":
    with tempfile.TemporaryDirectory() as folder:
        check(Path(folder))
