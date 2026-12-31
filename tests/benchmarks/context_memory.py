"""Experimental context policy. Give each installation and principal a private database."""
import json
import re
import sqlite3
from contextlib import closing


def size(value):
    return len(json.dumps(value, ensure_ascii=False).encode())


def words(text):
    return set(re.findall(r"[a-z0-9]+", text.lower())) - {
        "the", "a", "an", "is", "for", "and", "with", "of", "in", "to", "on", "what"}


class Archive:
    def __init__(self, path):
        self.path = path
        with closing(sqlite3.connect(path)) as db:
            db.executescript("""
                CREATE TABLE IF NOT EXISTS turns(
                    id INTEGER PRIMARY KEY, thread TEXT, topic TEXT, title TEXT,
                    description TEXT, body TEXT, active INTEGER);
                CREATE TABLE IF NOT EXISTS edges(
                    src INTEGER, dst INTEGER, kind TEXT, PRIMARY KEY(src,dst,kind));
            """)

    def save(self, thread, topic, title, description, message, tools, reply, references=()):
        # Only trusted host metadata establishes relationships. Model text is evidence.
        body = json.dumps(dict(message=message, tools=tools, reply=reply))
        with closing(sqlite3.connect(self.path)) as db, db:
            key = db.execute("INSERT INTO turns VALUES(NULL,?,?,?,?,?,1)",
                             (thread, topic, title, description, body)).lastrowid
            for kind, target in references:
                if kind not in ("relatedTo", "derivedFrom", "supersedes"):
                    raise ValueError(kind)
                db.execute("""INSERT OR IGNORE INTO edges SELECT ?,id,? FROM turns
                              WHERE title=? AND id<? ORDER BY id DESC LIMIT 1""",
                           (key, kind, target, key))
            return key

    def context(self, thread, topic, budget):
        """Keep a contiguous suffix of complete exchanges. Archive displaced evidence."""
        with closing(sqlite3.connect(self.path)) as db, db:
            recent, summaries = [], []
            left = budget - size(dict(recent=[], compacted=[]))
            dropping = False
            for key, subject, title, raw, active in db.execute(
                    "SELECT id,topic,title,body,active FROM turns WHERE thread=? ORDER BY id DESC",
                    (thread,)).fetchall():
                item = dict(id=key, **json.loads(raw))
                if not active or subject != topic or size(item) + 2 > left:
                    dropping = True
                if dropping:
                    if active:
                        db.execute("UPDATE turns SET active=0 WHERE id=?", (key,))
                    cue = dict(id=key, title=title)
                    if len(summaries) < 4 and size(cue) + 2 <= left:
                        summaries.append(cue)
                        left -= size(cue) + 2
                else:
                    recent.append(item)
                    left -= size(item) + 2
            return dict(recent=recent[::-1], compacted=summaries[::-1])

    def read(self, key, linked=True):
        with closing(sqlite3.connect(self.path)) as db:
            row = db.execute("SELECT title,description,body FROM turns WHERE id=?", (key,)).fetchone()
            if not row:
                return {"error": "Unknown memory"}
            result = dict(id=key, title=row[0], description=row[1], **json.loads(row[2]))
            if linked:
                result["links"] = [dict(id=i, title=t, relationship=k, direction=d)
                                   for i, t, k, d in db.execute("""
                    SELECT t.id,t.title,e.kind,CASE WHEN e.src=? THEN 'outgoing' ELSE 'incoming' END
                    FROM edges e JOIN turns t ON t.id=CASE WHEN e.src=? THEN e.dst ELSE e.src END
                    WHERE e.src=? OR e.dst=? ORDER BY t.id DESC""", (key,)*4)]
            return result

    def index(self, query, exclude=(), limit=4, deep=False):
        terms = words(query)
        matches = []
        with closing(sqlite3.connect(self.path)) as db:
            for key, title, description, body in db.execute(
                    "SELECT id,title,description,body FROM turns ORDER BY id DESC"):
                if key in exclude:
                    continue
                score = 3*len(terms & words(title)) + len(terms & words(description))
                if deep:
                    score += len(terms & words(body))
                if score:
                    matches.append((score, key, dict(id=key, title=title, description=description)))
        return [entry for _, _, entry in sorted(matches, reverse=True)[:limit]]

    def search(self, query, linked=True):
        return [self.read(hit["id"], linked) for hit in self.index(query, deep=True)]


def context_view(archive, arm, thread, topic, query, budget):
    if arm == "default":
        return {}
    managed = arm == "managed"
    view = archive.context(thread, "" if managed else topic, 96000 if managed else budget)
    if arm in ("index", "linked", "full"):
        entries = archive.index(query, {t["id"] for t in view["recent"]})
        if arm == "full":
            view["memories"] = [archive.read(e["id"]) for e in entries]
        else:
            view["memoryIndex"] = entries
    return view
