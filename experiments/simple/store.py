"""Single-process transactional records, revisioned documents and workflow designs."""
import os
import json
import sqlite3
import time
import uuid

from jsonschema import Draft202012Validator, validate


def uid():
    return uuid.uuid4().hex


def require(ok, reason="revision conflict"):
    if not ok:
        raise ValueError(reason)


class Store:
    def __init__(self, path):
        self.db = sqlite3.connect(path)
        self.db.execute("CREATE TABLE IF NOT EXISTS records (kind, id, body, PRIMARY KEY(kind,id))")

        self.db.execute("""CREATE INDEX IF NOT EXISTS live_runs ON records(kind)
            WHERE kind='run' AND json_extract(body,'$.state') NOT IN ('completed','failed','cancelled')""")

    def open_runs(self):
        rows = self.db.execute("""SELECT body FROM records WHERE kind='run'
            AND json_extract(body,'$.state') NOT IN ('completed','failed','cancelled') ORDER BY rowid""")
        return (json.loads(body) for (body,) in rows)

    def get(self, kind, key, default=None):
        row = self.db.execute("SELECT body FROM records WHERE kind=? AND id=?", (kind, key)).fetchone()
        if row:
            return json.loads(row[0])
        if default is None:
            raise KeyError(f"Unknown {kind} {key}")
        return default

    def put(self, kind, key, value):
        self.db.execute("""INSERT INTO records VALUES(?,?,?)
            ON CONFLICT(kind,id) DO UPDATE SET body=excluded.body""",
                        (kind, key, json.dumps(value, allow_nan=False)))
        return value

    def items(self, kind, **filters):
        rows = self.db.execute("SELECT body FROM records WHERE kind=? ORDER BY rowid DESC", (kind,))
        return [v for (body,) in rows if (v := json.loads(body)) is not None
                and all(v.get(k) == x for k, x in filters.items())]

    def document(self, action, p):
        if action in ("define", "type"):
            name, version = p["name"], p["version"]
            key = json.dumps([name, version])
            if action == "type":
                return self.get("schema", key)
            require(version == len(self.items("schema", name=name)) + 1)
            check_schema(p["schema"])
            return self.put("schema", key, p)
        if action in ("search", "recall"):
            return self.search(p["query"], p.get("name"), p.get("personal"), p.get("follow"))
        key = p.get("id") or uid()
        if action == "read":
            if "revision" in p:
                return self.get("revision", json.dumps([key, p["revision"]]))
            return self.get("doc", key)
        old = self.get("doc", key, {})
        require(p["expectedRevision"] == old.get("revision", 0))
        if action == "forget":
            require(old, "missing document")
            self.db.execute("DELETE FROM records WHERE (kind='doc' AND id=?) OR "
                            "(kind='revision' AND json_extract(body,'$.id')=?)", (key, key))
            return {"id": key, "forgotten": True}
        require(action in ("save", "migrate"), "unknown document action")
        if old:
            require(old["name"] == p["name"])
            require(p["version"] > old["version"] if action == "migrate" else p["version"] == old["version"])
        validate(p["payload"], self.document("type", p)["schema"])
        for link in p.get("links", []):
            require(link["kind"] in ("supports", "contradicts", "supersedes"), "invalid link")
            self.get("doc", link["id"])
        doc = dict(p, id=key, revision=p["expectedRevision"] + 1, updated=int(time.time()))
        self.put("revision", json.dumps([key, doc["revision"]]), doc)
        return self.put("doc", key, doc)

    def search(self, query, name=None, personal=None, follow=False):
        import re
        words = set(re.findall(r"\w+", query.casefold()))
        docs = {d["id"]: d for d in self.items("doc")}
        stale = {l["id"] for d in docs.values() for l in d.get("links", []) if l["kind"] == "supersedes"}
        hits = {}
        for key, d in docs.items():
            if name and name != d["name"] or personal is not None and personal != d.get("personal", False):
                continue
            if key in stale:
                continue
            score = len(words.intersection(re.findall(r"\w+", json.dumps(d["payload"], ensure_ascii=False).casefold())))
            if score or not words:
                hits[key] = score
        if follow:
            for key in list(hits):
                for link in docs[key].get("links", []):
                    target = docs.get(link["id"])
                    if target and (personal is None or personal == target.get("personal", False)):
                        hits.setdefault(link["id"], 0)
        return [docs[k] for k in sorted(hits, key=hits.get, reverse=True)[:32]]

    def manage(self, action, p):
        if action == "list":
            return {"workflows": [w["id"] for w in self.items("workflow")], "blocks": sorted(KINDS)}
        key = p["id"]
        w = self.get("workflow", key, dict(id=key, revision=0, published=None, draft=None, history=[]))
        if action == "get":
            return w
        if action == "revision":
            require(p["version"] in w["history"], "unknown version")
            return self.get("design", p["version"])
        require((p["revision"], p["published"]) == (w["revision"], w["published"]))
        if action == "save":
            require(p["design"]["id"] == key, "incorrect design ID")
            w["draft"] = p["design"]
        elif action == "discard":
            w["draft"] = None
        elif action == "unpublish":
            w["published"] = None
            w["design"] = None
        elif action in ("check", "publish", "try"):
            design = w["draft"] or w.get("design")
            errors = check_design(design)
            if action == "check":
                return errors
            require(not errors, ", ".join(errors))
            version = uid()
            self.put("design", version, design)
            if action == "try":
                return self.session(dict(workflow=key, draft=True, workflowVersion=version))
            w.update(published=version, design=design)
            w["history"].append(version)
        else:
            raise ValueError("unknown workflow action")
        w["revision"] += 1
        return self.put("workflow", key, w)

    def session(self, p):
        key = uid()
        name = p.get("workflow") or self.get("setting", "default", "")
        profile = p.get("environmentId") or "none"
        require(profile == "none" or profile == "host" and host_available(), "unsupported session environment")
        return self.put("session", key, dict(sessionId=key, workflow=name, revision=1,
                        archived=False, title=p.get("title", ""), environmentId=profile,
                        draft=p.get("draft", False), workflowVersion=p.get("workflowVersion")))


def host_available():
    return bool(os.geteuid() and os.path.isdir(os.getenv("ORUX_HOST_DIR", "")))


def check_schema(schema):
    require("$ref" not in json.dumps(schema) and "$dynamicRef" not in json.dumps(schema), "use inline schemas")
    Draft202012Validator.check_schema(schema)


KINDS = {"Workflow Input", "Confirmation", "Choice", "Text", "Structured", "Condition",
         "Return", "Set variable", "Merge", "Create Context", "Custom Inference", "Custom Agent",
         "Agent", "Inference", "Agent records", "Validate settlement", "Call workflow", "Shell"}


def check_design(d):
    if not d or not d.get("rows"):
        return ["missing rows"]
    rows = {r["id"]: r for r in d["rows"]}
    errors = []
    if len(rows) != len(d["rows"]) or d["start"] not in rows:
        errors.append("duplicate row or missing start")
    if not any(r["kind"] == "Return" for r in rows.values()):
        errors.append("missing Return")
    for row in rows.values():
        if row["kind"] not in KINDS:
            errors.append("unsupported " + row["kind"])
        if row["kind"] != "Return" and (not row.get("routes") or
                any(route["to"] not in rows for route in row["routes"])):
            errors.append("invalid routes at " + row["id"])
        if row["kind"] in ("Text", "Structured"):
            check_schema(row.get("schema", {}))
        if row["kind"] == "Call workflow" and not (row.get("workflow") and row.get("version")):
            errors.append("pin the child revision")
    for outcome in d.get("callable", {}).get("outcomes", []):
        check_schema(outcome["schema"])
    check_schema(d.get("callable", {}).get("input", {}).get("contract", {}))
    return errors
