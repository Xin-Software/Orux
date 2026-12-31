"""A separate consumer of compacted episodes. The foreground never waits for model work."""
import json
import math
from episodes import Transcript, terms


class Windows:
    """Attach before recording turns. Run one consumer per private archive."""

    def __init__(self, path):
        self.archive = Transcript(path, "extract", None)
        with self.archive.connection() as db:
            db.executescript("""
                CREATE TABLE IF NOT EXISTS stream(
                  id INTEGER PRIMARY KEY REFERENCES nodes, observed REAL, consumed INTEGER DEFAULT 0);
                CREATE TRIGGER IF NOT EXISTS observe AFTER INSERT ON nodes
                  WHEN NEW.kind='turn' BEGIN
                  INSERT INTO stream(id,observed) VALUES(NEW.id,(julianday('now')-2440587.5)*86400);
                END;
                CREATE TABLE IF NOT EXISTS facts(
                  name TEXT, revision INTEGER, value TEXT, sources TEXT, PRIMARY KEY(name,revision));
                CREATE VIEW IF NOT EXISTS latest_facts AS
                  SELECT * FROM facts f WHERE revision=(
                    SELECT max(revision) FROM facts WHERE name=f.name);
            """)

    def current(self, query=""):
        with self.archive.connection() as db:
            return [dict(key=r["name"], revision=r["revision"], value=r["value"],
                         links=[dict(relationship="derivedFrom",id=i) for i in json.loads(r["sources"])])
                    for r in db.execute("SELECT * FROM latest_facts ORDER BY name")
                    if not query or terms(query) & terms(r["name"]+" "+r["value"])]

    def history(self, name):
        with self.archive.connection() as db:
            return [dict(revision=r["revision"], value=r["value"], sources=json.loads(r["sources"]))
                    for r in db.execute("SELECT * FROM facts WHERE name=? ORDER BY revision",(name,))]

    def window(self, span):
        if not math.isfinite(span) or span <= 0:
            raise ValueError("Invalid time window")
        with self.archive.connection() as db:
            sources = list(db.execute("""
                SELECT n.parent AS episode,min(s.observed) AS start,max(s.observed) AS end
                FROM stream s JOIN nodes n USING(id)
                WHERE s.consumed=0 AND n.parent IS NOT NULL
                GROUP BY n.parent ORDER BY start,min(s.id) LIMIT 8"""))
        return [dict(episode=r["episode"],start=r["start"],end=r["end"],
                     turns=self.archive.restore(r["episode"])["turns"])
                for r in sources if r["start"]-sources[0]["start"] < span]

    def consume(self, infer, span=3600):
        episodes = self.window(span)
        if not episodes:
            return False
        existing = self.current()
        prior = {f["key"]:f["revision"] for f in existing}
        updates = infer(existing,episodes)
        ids = {e["episode"] for e in episodes}
        if not isinstance(updates,list) or len(updates)>16:
            raise ValueError("Invalid update set")
        seen = set()
        with self.archive.connection() as db:
            db.execute("BEGIN IMMEDIATE")
            for item in updates:
                key, value, sources = item["key"], item["value"], item["sources"]
                if (not isinstance(key,str) or not key.strip() or len(key)>120 or key in seen
                        or not isinstance(value,str) or not value.strip() or len(value)>800
                        or not isinstance(sources,list) or not sources
                        or any(type(i) is not int or i not in ids for i in sources)):
                    raise ValueError("Invalid fact or unsupported source")
                seen.add(key)
                db.execute("INSERT INTO facts VALUES(?,?,?,?)",
                           (key,prior.get(key,0)+1,value,json.dumps(sorted(set(sources)))))
            for e in episodes:
                changed = db.execute("""UPDATE stream SET consumed=1 WHERE consumed=0 AND
                    id IN (SELECT id FROM nodes WHERE parent=?)""",(e["episode"],)).rowcount
                if changed != len(e["turns"]):
                    raise RuntimeError("Overlapping consumption")
        return True

    def run(self, stop, infer, interval, span):
        if not math.isfinite(interval) or interval<0:
            raise ValueError("Invalid interval")
        if interval:
            while not stop.wait(interval):
                self.consume(infer, span)

