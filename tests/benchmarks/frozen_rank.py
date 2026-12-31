"""Rank active, synthetic benchmark memories. Labels enter only the oracle and scorer."""
from contextlib import closing
from hashlib import sha256
from http.client import HTTPSConnection
import json
import os
from pathlib import Path
import re
import sqlite3
import time

ARCHIVE = Path(__file__).resolve().parents[2]/"benchmarks/unified-memory/2026-12-31-host"
NOISE = set("the what with which that and reply only unknown number unavailable for should use was this from".split())
ARMS = ("native", "semantic", "hybrid", "graph", "expanded", "oracle")


def archive(worker, seed, point):
    source = ARCHIVE/f"{worker}-{seed}.jsonl"
    rows = [json.loads(line) for line in source.read_text().splitlines()]
    authored = {r["node"]["Id"]:r["node"] for r in rows if r["kind"]=="memory" and r["point"]<=point}
    snapshot, = [r for r in rows if r["kind"]=="snapshot" and r["point"]==point]
    assert snapshot["summaries"]==len(authored)
    redirects = snapshot["redirects"]
    assert len(authored)+point-len(redirects)==snapshot["active"]
    cards = {r["case"]:r["cards"] for r in rows if r["point"]==point and r.get("arm")=="forget"}
    assert len(cards)==9
    return authored, redirects, cards, sha256(source.read_bytes()).hexdigest()


def evidence(point):
    start = point-32
    return dict(current=[start+19],history=[2],ownership=[start+5,start+13,start+4],
                rationale=[start+5,start+12,start+10],capacity=[14,start+21],
                probe=[start+18],scope=[3],unknown=[],neighbour=[start+29])


def resolve(key, redirects):
    seen = set()
    while key in redirects:
        assert key not in seen
        seen.add(key)
        key = redirects[key]
    return key


def targets(point, case, redirects):
    return list(dict.fromkeys(resolve(f"m{i}",redirects) for i in evidence(point)[case]))


def lexical(state, prompt):
    words = list(dict.fromkeys(w for w in re.findall("[a-z0-9]{2,}",prompt.lower()) if w not in NOISE))
    terms = " OR ".join(f'"{w}"' for w in words[:20])
    with closing(sqlite3.connect(state/"orux.db")) as db:
        return [k for k, in db.execute("""SELECT n.id FROM graph_search f JOIN graph_nodes n
          ON n.rowid=f.rowid WHERE graph_search MATCH ? AND n.redirect IS NULL
          ORDER BY bm25(graph_search,3,2,1),n.rowid DESC""",(terms,))]


def embed(texts):
    for attempt in range(4):
        conn = HTTPSConnection("api.openai.com",timeout=100)
        try:
            body = dict(model="text-embedding-3-small",dimensions=256,input=texts)
            conn.request("POST","/v1/embeddings",json.dumps(body).encode(),
                         {"Content-Type":"application/json",
                          "Authorization":"Bearer "+os.environ["ORUX_TESTING_OPENAI_KEY"]})
            with conn.getresponse() as response:
                result = json.load(response)
                if response.status==200:
                    assert [v["index"] for v in result["data"]]==list(range(len(texts)))
                    return [v["embedding"] for v in result["data"]],result["usage"]["total_tokens"]
                if response.status!=429 and response.status<500:
                    raise RuntimeError(f"Embedding HTTP {response.status}")
        finally:
            conn.close()
        time.sleep(2**attempt)
    raise RuntimeError("Embedding retries exhausted")


def semantic(graph, questions):
    texts = ["\n".join(n["Body"][k] for k in ("Title","Description","Content")) for n in graph.values()]
    texts.extend(q.split(" Reply only")[0] for q,_ in questions.values())
    vectors, tokens = [], 0
    for start in range(0,len(texts),1024):
        batch, usage = embed(texts[start:start+1024])
        vectors.extend(batch)
        tokens += usage
    docs = dict(zip(graph,vectors[:len(graph)],strict=True))
    def rank(query):
        return sorted(graph,key=lambda k:-sum(a*b for a,b in zip(query,docs[k],strict=True)))
    return {k:rank(q) for k,q in zip(questions,vectors[len(graph):],strict=True)}, tokens


def links(node, graph, redirects):
    for edge in node["Body"]["Links"] or []:
        key = resolve(edge["Id"], redirects)
        if key in graph and key!=node["Id"]:
            yield dict(id=key,relationship=edge["Description"],title=graph[key]["Body"]["Title"],
                       description=graph[key]["Body"]["Description"])


def rankings(graph, redirects, lexical_ids, dense):
    scores = dict.fromkeys(graph,0.)
    for order in (lexical_ids,dense):
        for i,k in enumerate(order,1):
            scores[k] += 1/(10+i)
    hybrid = sorted(graph,key=scores.get,reverse=True)
    latest = max(max(n["Sources"]) for n in graph.values())
    temporal = {k:v*(1+.25*max(graph[k]["Sources"])/latest)
                for k,v in scores.items()}
    boosted = temporal.copy()
    for k in hybrid[:6]:
        for link in links(graph[k],graph,redirects):
            boosted[link["id"]] += .35*scores[k]
    return dict(native=lexical_ids,semantic=dense,hybrid=hybrid,
                temporal=sorted(graph,key=temporal.get,reverse=True),
                graph=sorted(graph,key=boosted.get,reverse=True))


def cards(graph, redirects, keys, arm):
    full = arm in ("oracle","expanded")
    result = []
    for k in keys[:6 if full else 3]:
        n = graph[k]
        b = n["Body"]
        row = dict(id=k,revision=n["Revision"],title=b["Title"],description=b["Description"],updated=n["Updated"])
        if full:
            row.update(content=b["Content"],links=list(links(n,graph,redirects)),lastSource=max(n["Sources"]))
        if arm=="expanded" and len(json.dumps(result+[row]).encode())>4096:
            break
        result.append(row)
    return result
