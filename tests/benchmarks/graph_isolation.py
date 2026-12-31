"""Exercise the Host reader during an independent, interrupted SQLite write."""
from contextlib import closing
from pathlib import Path
import sqlite3
import tempfile

from evolution_host import Evolution, ROLE, exchange, service


def check(root):
    meter=Evolution(False)
    def host(fresh=False):
        return service(root,"host",meter,fresh,template=None,role=ROLE,window=32768,
                       experience_bytes=2048,discovery_window=8,memory="combined",
                       index_policy="unified")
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
    for i,q in enumerate(("open:m1","search:evidence")):
        meter.begin("script","foreground")
        meter.query=q
        with host() as (api,work):
            exchange(api,work,meter,f"after-{i}",f"probe-{i}","Read")
        assert "m1" in meter.reads
    with closing(sqlite3.connect(db)) as inspect:
        assert inspect.execute("PRAGMA integrity_check").fetchone()==("ok",)
        assert not inspect.execute("PRAGMA foreign_key_check").fetchone()


if __name__=="__main__":
    with tempfile.TemporaryDirectory() as folder:
        check(Path(folder))
