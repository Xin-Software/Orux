"""Check literal four-digit identifiers against direct event citations, not factual entailment."""
import json
import re
import sys
from pathlib import Path

from evolution_cases import scenario


def codes(text):
    return set(re.findall(r"(?<!\d)\d{4}(?!\d)", text))


def audit(rows):
    seed = rows[0]["seed"]
    history, _ = scenario(seed)
    inputs = {f"train-{i}":codes(request+" "+tool) for i,(request,tool) in enumerate(history)}
    versions = {(v["id"],v["revision"]):v for v in rows if v["kind"]=="memory"}
    last = next(v["current"] for v in rows if v["kind"]=="snapshot" and v["point"]==96)
    for (key, rev), doc in versions.items():
        known = set().union(*(inputs[source] for source in doc["sources"]))
        mentioned = codes(json.dumps(doc["payload"], ensure_ascii=False))
        absent = sorted(mentioned-known)
        yield dict(seed=seed,worker=doc["worker"],id=key,revision=rev,final=last.get(key)==rev,
                   point=doc["point"],count=len(mentioned),absent=absent,
                   elsewhere={n:[s for s,v in inputs.items() if n in v and int(s[6:])<doc["point"]]
                              for n in absent})


if __name__ == "__main__":
    for file in sys.argv[1:]:
        rows = [json.loads(line) for line in Path(file).read_text().splitlines() if line.strip()]
        for item in audit(rows):
            print("AUDIT "+json.dumps(item))
