"""Isolated retrieval stress test. Populate memory nodes without creating fake operational runs."""
from contextlib import closing
import json
from pathlib import Path
import sqlite3
import tempfile
import time

from evolution_host import Evolution, ROLE, exchange, service


def fill(db, start, end):
    db.executemany("INSERT INTO graph_nodes(id,revision,created) VALUES(?,1,1)",
                   [(f"s{i}",) for i in range(start,end)])
    def values(i):
        key=f"s{i}"
        body=dict(Title=f"Station {i} inspection",Description="Completed maintenance",
                  Content=f"Relay {i%53} inspection. Sensor tag unique{i}. No changes.",
                  Links=[dict(Id="s2" if i==1 else "s1",Description="Previous inspection")])
        return key,json.dumps(dict(Id=key,Revision=1,Created=1,Updated=1,Protected=False,
                                   Sources=[1],Body=body),separators=(",",":"))
    db.executemany("INSERT INTO graph_versions VALUES(?,1,?)",map(values,range(start,end)))
    db.execute("""INSERT INTO graph_search(rowid,title,description,content)
        SELECT n.rowid,json_extract(data,'$.Body.Title'),json_extract(data,'$.Body.Description'),
            json_extract(data,'$.Body.Content') FROM graph_nodes n JOIN graph_versions USING(id,revision)
        WHERE n.id GLOB 's*' AND n.rowid NOT IN (SELECT rowid FROM graph_search)""")
    assert not db.execute("PRAGMA foreign_key_check").fetchone()


def stress(root):
    state=root/"state"
    meter=Evolution(False)
    def host(fresh=False):
        return service(root,"host",meter,fresh,template=None,role=ROLE,window=32768,
                       experience_bytes=4096,discovery_window=8,memory="combined",
                       index_policy="unified")
    meter.begin("script","foreground")
    with host(True) as (api,work):
        exchange(api,work,meter,"origin","origin","Initial archive")
    path=state/"orux.db"
    start=1
    for count in (96,672,2880,8640,17280,35040):
        with closing(sqlite3.connect(path)) as db,db:
            fill(db,start,count+1)
        start=count+1
        with closing(sqlite3.connect(path)) as db:
            size=db.execute("PRAGMA page_count").fetchone()[0]*db.execute("PRAGMA page_size").fetchone()[0]
            assert db.execute("SELECT count(*) FROM graph_nodes WHERE id GLOB 's*'").fetchone()==(count,)
        meter.begin("script","foreground")
        with host() as (api,work):
            for i,query in enumerate(("open:s1",f"search:unique{count}","search:inspection")):
                meter.begin("script","foreground")
                meter.query=query
                begin=time.monotonic()
                exchange(api,work,meter,f"scale-{count}-{i}",f"test-{count}-{i}","Review inspection")
                ms=round((time.monotonic()-begin)*1000)
                assert 1<=len(meter.reads)<=4,meter.reads
                if i==0:
                    assert meter.reads==["s1"] and meter.exposed["links"]==1
                if i==1:
                    assert f"s{count}" in meter.reads
                print("SCALE",json.dumps(dict(nodes=count,bytes=size,query=query,ms=ms,
                                              results=len(meter.reads))),flush=True)


if __name__=="__main__":
    with tempfile.TemporaryDirectory() as folder:
        stress(Path(folder))
