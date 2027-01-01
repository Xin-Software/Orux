"""Private, single-writer Host experiment. One database per installation and principal."""
import json
import re
import sqlite3
from contextlib import closing, contextmanager
from threading import Event, Thread


def size(obj):
    return len(json.dumps(obj).encode())


def terms(value):
    return set(re.findall(r"\w+", value.casefold())) - set(
        "a an the is for with in to on of this its what which how do only or reply if unavailable".split())


def brief(value, limit=120):
    return " ".join(value.split())[:limit]


def preview(body):
    data = json.loads(body)
    # Keep the full retrieval receipt in the archive without recursively replaying evidence.
    for call in data["tools"]:
        if call["name"] in ("search_memory", "read_memory", "restore_memory"):
            call["result"] = {"retrieved": call.get("ids", [])}
    return data


class Transcript:
    def __init__(self, path, strategy, infer, *, budget=4096, frequency=0):
        if strategy not in ("extract", "foreground", "background") or budget < 512:
            raise ValueError("Invalid compaction policy")
        if not 0 <= frequency <= 86400:
            raise ValueError("Discovery interval must be 0..86400 seconds")
        self.path, self.strategy, self.infer = path, strategy, infer
        self.budget, self.frequency = budget, frequency
        self.stop = Event()
        self.errors = []
        with self.connection() as db:
            db.executescript("""
                CREATE TABLE IF NOT EXISTS nodes(
                    id INTEGER PRIMARY KEY, thread TEXT, kind TEXT, title TEXT, summary TEXT,
                    body TEXT, parent INTEGER REFERENCES nodes, depth INTEGER, source INTEGER REFERENCES nodes);
                CREATE UNIQUE INDEX IF NOT EXISTS learned ON nodes(source) WHERE kind='knowledge';
                CREATE INDEX IF NOT EXISTS children ON nodes(parent,id);
                CREATE TABLE IF NOT EXISTS jobs(
                    id INTEGER REFERENCES nodes, task TEXT, PRIMARY KEY(id,task));
            """)

    @contextmanager
    def connection(self):
        with closing(sqlite3.connect(self.path)) as db, db:
            db.row_factory = sqlite3.Row
            db.execute("PRAGMA foreign_keys=ON")
            yield db

    def __enter__(self):
        self.worker = Thread(target=self.loop, daemon=True)
        self.worker.start()
        return self

    def __exit__(self, *exc):
        self.stop.set()
        self.worker.join()

    def loop(self):
        import time
        due = time.monotonic() + self.frequency
        while not self.stop.wait(.1):
            try:
                if self.strategy == "background":
                    self.process("summary")
                if self.frequency and time.monotonic() >= due:
                    self.process("knowledge")
                    due = time.monotonic() + self.frequency
            except Exception as error:
                # Stop paid retries. The transaction leaves pending jobs available after restart.
                self.errors.append(type(error).__name__)
                return

    def append(self, thread, message, tools, reply, status="handled"):
        body = json.dumps(dict(message=message, tools=tools, reply=reply, status=status))
        with self.connection() as db:
            return db.execute("INSERT INTO nodes VALUES(NULL,?,'turn',?,?,?,NULL,0,NULL)",
                              (thread, brief(message, 70), brief(message), body)).lastrowid

    def group(self, db, rows):
        depth = max(r["depth"] for r in rows) + 1
        kind = "episode" if depth == 1 else "collection"
        clues = []
        for r in rows:
            clue = brief(r["summary"], 95)
            if r["kind"] == "turn":
                turn = preview(r["body"])
                evidence = [c["result"] for c in turn["tools"] if c["name"] == "inspect_once"]
                if evidence:
                    clue += " " + brief(str(evidence))
            clues.append(clue)
        key = db.execute("INSERT INTO nodes VALUES(NULL,?,?,?,?,NULL,NULL,?,NULL)",
                         (rows[0]["thread"], kind, rows[0]["title"], brief(" | ".join(clues), 440), depth)).lastrowid
        db.executemany("UPDATE nodes SET parent=? WHERE id=?", [(key, r["id"]) for r in rows])
        if self.strategy != "extract":
            db.execute("INSERT INTO jobs VALUES(?,'summary')", (key,))
        if self.frequency and depth == 1:
            db.execute("INSERT INTO jobs VALUES(?,'knowledge')", (key,))
        return key

    def compact(self, thread, close=False):
        # Topic and tool boundaries influence grouping only after pressure or explicit closure.
        with self.connection() as db:
            db.execute("BEGIN IMMEDIATE")
            turns = list(db.execute("""SELECT * FROM nodes WHERE thread=? AND parent IS NULL
                                       AND kind='turn' ORDER BY id""", (thread,)))
            cost = [size(dict(id=r["id"], **preview(r["body"]))) + 2 for r in turns]
            remaining = sum(cost)
            if close or remaining + 40 > self.budget:
                while turns and (close or remaining > self.budget * .65):
                    n = 1
                    while n < min(4, len(turns)):
                        prev, cur = turns[n-1], turns[n]
                        if cost[n] > self.budget // 2 or cost[n-1] > self.budget // 2:
                            break
                        if preview(prev["body"])["tools"]:
                            break
                        if n >= 2 and not terms(prev["title"]) & terms(cur["title"]):
                            break
                        n += 1
                    self.group(db, turns[:n])
                    remaining -= sum(cost[:n])
                    del turns[:n], cost[:n]
            # Merge adjacent equal-depth subtrees. Do not summarise the original evidence in place.
            roots = list(db.execute("""SELECT * FROM nodes WHERE thread=? AND parent IS NULL
                                      AND depth>0 ORDER BY id""", (thread,)))
            roots.sort(key=lambda r: self.first(db, r["id"]))
            while len(roots) > 2:
                i = next((i for i in range(len(roots)-1) if roots[i]["depth"] == roots[i+1]["depth"]), 0)
                key = self.group(db, roots[i:i+2])
                roots[i:i+2] = [db.execute("SELECT * FROM nodes WHERE id=?", (key,)).fetchone()]
        if self.strategy == "foreground":
            self.process("summary")

    @staticmethod
    def first(db, key):
        children = [r[0] for r in db.execute("SELECT id FROM nodes WHERE parent=?", (key,))]
        return min((Transcript.first(db, child) for child in children), default=key)

    def process(self, task):
        with self.connection() as db:
            pending = list(db.execute("""SELECT id FROM jobs j WHERE task=? AND
                (task='summary' OR NOT EXISTS(SELECT 1 FROM jobs s WHERE s.id=j.id AND s.task='summary'))
                ORDER BY id""", (task,)))
        for row in pending:
            key = row[0]
            node = self.read(key)
            if node["kind"] == "collection":
                evidence = [self.read(link["id"])["summary"] for link in node["links"]
                            if link["relationship"] == "contains"]
            else:
                evidence = self.restore(key)["turns"]
            value = self.infer(task, evidence)
            if not isinstance(value, str) or not value.strip():
                raise ValueError("Empty inference")
            with self.connection() as db:
                if task == "summary":
                    db.execute("UPDATE nodes SET summary=? WHERE id=?", (brief(value, 480), key))
                elif value.strip().upper() != "NONE":
                    db.execute("""INSERT OR IGNORE INTO nodes
                        SELECT NULL,thread,'knowledge',?,?,NULL,NULL,0,id FROM nodes WHERE id=?""",
                               (brief(value, 70), brief(value, 480), key))
                db.execute("DELETE FROM jobs WHERE id=? AND task=?", (key, task))

    @staticmethod
    def link(row, relation):
        return dict(id=row["id"], title=row["title"], relationship=relation)

    def read(self, key, linked=True):
        if type(key) is not int or not 0 < key < 2**63:
            return {"error": "Invalid ID"}
        with self.connection() as db:
            r = db.execute("SELECT * FROM nodes WHERE id=?", (key,)).fetchone()
            if not r:
                return {"error": "Unknown memory"}
            result = dict(id=key, kind=r["kind"], title=r["title"], summary=r["summary"], links=[])
            if r["body"]:
                result.update(preview(r["body"]))
            for other in db.execute("""SELECT * FROM nodes WHERE parent=? OR source=? OR id=? OR id=?
                                       ORDER BY id""", (key, key, r["parent"], r["source"])):
                relation = ("partOf" if other["id"] == r["parent"] else
                            "derivedFrom" if other["id"] == r["source"] else
                            "supports" if other["source"] == key else "contains")
                result["links"].append(self.link(other, relation))
            return result

    def restore(self, key, after=0):
        node = self.read(key)
        if "error" in node:
            return node
        with self.connection() as db:
            rows = list(db.execute("""WITH RECURSIVE tree(id) AS (
                SELECT COALESCE(source,id) FROM nodes WHERE id=?
                UNION SELECT n.id FROM nodes n JOIN tree t ON n.parent=t.id)
                SELECT id,body FROM nodes JOIN tree USING(id)
                WHERE kind='turn' AND id>? ORDER BY id LIMIT 5""", (key, after)))
        return dict(id=key, links=node["links"],
                    turns=[dict(id=r["id"], **preview(r["body"])) for r in rows[:4]],
                    nextAfter=rows[3]["id"] if len(rows)>4 else None)

    def index(self, query, exclude=(), deep=False):
        tokens = terms(query)
        found = []
        with self.connection() as db:
            for r in db.execute("SELECT * FROM nodes WHERE kind!='collection'"):
                if r["id"] in exclude:
                    continue
                content = r["summary"]
                if deep and r["body"]:
                    content += " "+json.dumps(preview(r["body"]))
                rank = len(tokens & terms(content))
                if rank:
                    card = dict(id=r["id"], kind=r["kind"], title=r["title"],
                                description=brief(r["summary"], 125))
                    found.append((rank, r["id"], card))
        return [c for _,_,c in sorted(found, reverse=True)[:4]]

    def search(self, query, linked=True):
        return [self.read(x["id"]) for x in self.index(query, deep=True)]

    def view(self, thread, query):
        self.compact(thread)
        view = dict(recent=[], compacted=[])
        with self.connection() as db:
            roots = list(db.execute("""SELECT * FROM nodes WHERE thread=? AND parent IS NULL
                                       AND kind!='knowledge' ORDER BY id""", (thread,)))
            for r in sorted(roots, key=lambda x:self.first(db, x["id"])):
                if r["body"]:
                    view["recent"].append(dict(id=r["id"], **preview(r["body"])))
                else:
                    view["compacted"].append(dict(id=r["id"], summary=r["summary"]))
        while size(view) > self.budget and view["compacted"]:
            view["compacted"].pop(0)
        view["memoryIndex"] = self.index(query, {r["id"] for r in view["recent"]+view["compacted"]})
        return view

    def metrics(self):
        with self.connection() as db:
            return dict(nodes=dict(db.execute("SELECT kind,count(*) FROM nodes GROUP BY kind")),
                        depth=db.execute("SELECT max(depth) FROM nodes").fetchone()[0],
                        pending=db.execute("SELECT count(*) FROM jobs").fetchone()[0],
                        errors=self.errors)

