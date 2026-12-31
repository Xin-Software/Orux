"""Check exact source IDs, revision continuity, links and literal identifier support."""
from collections import Counter
from itertools import product
import json
from pathlib import Path
import sys

from evolution_archive import render
from evolution_audit import codes
from evolution_cases import scenario
from evolution_report import MODELS, WORKERS, validate


def audit(rows):
    history, _ = scenario(rows[0]["seed"], True)
    originals = {f"train-{i}": codes(message+" "+tool)
                 for i,(message,tool) in enumerate(history)}
    replies = {r["event"]:codes(r["reply"]) for r in rows if r["kind"]=="practice"}
    prior, previous_codes = {}, {}
    last = next(r["current"] for r in rows if r["kind"]=="snapshot" and r["point"]==128)
    for row in rows:
        if row["kind"]!="memory":
            continue
        key, revision, point = row["id"], row["revision"], row["point"]
        before = prior.get(key, dict(revision=0, payload={}, sources=[]))
        if revision != before["revision"]+1:
            raise ValueError("Missing or reordered revision")
        available = {k for k in originals if int(k[6:])<point}
        sources = set(row["sources"])
        if not sources or sources-available or len(sources)>64:
            raise ValueError("Missing, stale or future source")
        known = set().union(*(originals[s] for s in sources))
        echoes = set().union(*(replies.get(s,set()) for s in sources))
        mentions = codes(json.dumps(row["payload"],ensure_ascii=False))
        gaps = mentions-known
        earlier = codes(json.dumps(before["payload"],ensure_ascii=False))
        expired = gaps & previous_codes.get(key,set())
        previous_codes.setdefault(key,set()).update(known)
        prior[key] = row
        yield dict(id=key, revision=revision, final=last.get(key)==revision,
                   count=len(mentions), gaps=sorted(gaps), newGaps=sorted(gaps-earlier),
                   previouslyCited=sorted(expired), atCapacity=len(sources)==64,
                   replyOnly=sorted(gaps & echoes),
                   unseen=sorted(gaps-set().union(*(originals[s] for s in available))),
                   dropped=sorted(set(before["sources"])-sources),
                   dangling=sorted(e["id"] for e in row["links"] if e["id"] not in prior))
    if last != {k:v["revision"] for k,v in prior.items()}:
        raise ValueError("Stale final revision")


def report(rows):
    validate(rows, lineage=True)
    for worker in WORKERS:
        batch = [r for r in rows if r["worker"]==worker]
        windows = [r for r in batch if r["kind"]=="window"]
        print(worker, "worker tokens",sum(r["tokens"] for r in windows),
              "practice searches",sum(r["view"]["retrieval"]["calls"] for r in windows))
        arms = ["experience"] if worker=="none" else ["lineage","direct","preview"]
        for model,arm in product(MODELS,arms):
            group = [r for r in batch if r["kind"]=="trial" and r["model"]==model and r["arm"]==arm]
            fields = Counter()
            for r in group:
                fields.update(r["fieldBytes"])
            print(worker,model,arm,len(group),sum(r["correct"] for r in group),
                  round(sum(r["tokens"] for r in group)/len(group)),fields)


if __name__=="__main__":
    all_rows = []
    for filename in sys.argv[1:]:
        path = Path(filename)
        rows = [json.loads(line) for line in path.read_text().splitlines()]
        all_rows.extend(rows)
        if rows[0]["worker"]!="none":
            for item in audit(rows):
                print(path.stem,json.dumps(item))
            page = path.with_suffix(".md")
            text = render(path, lineage=True)
            if page.exists() and page.read_text()!=text:
                raise ValueError(f"Memory differs from {path}")
            page.write_text(text)
    report(all_rows)
