"""Directed edge overlays and read-only navigation for the frozen synthetic graphs."""
from collections import deque
from hashlib import sha256
import json
import re
from statistics import median

from frozen_rank import NOISE, lexical, resolve, targets
from investigation import GUIDE, tool
from investigation_report import SOURCE

PHASES = {"A":("pages","outgoing","both","free","prefer","only"),
          "B":("automatic","luna","sol")}
NAV = ("Use the index and broad search as entry points. Prefer reading specific memories and "
       "following useful relationships in depth. You can read several IDs together. "
       "Return to broad search if the graph does not lead to useful evidence.")
FREE = "Search broadly or read particular memories and their relationships as you judge useful."


def fingerprint_bodies(graph):
    rows = {k:[n["Body"][x] for x in ("Title","Description","Content")] for k,n in graph.items()}
    return sha256(json.dumps(rows,sort_keys=True).encode()).hexdigest()


def original(graph,redirects):
    return [(k,resolve(link["Id"],redirects),link["Description"]) for k,n in graph.items()
            for link in n["Body"]["Links"] or [] if resolve(link["Id"],redirects) in graph]


def unique(edges):
    seen = set()
    result = []
    for a,b,label in edges:
        if a==b or (a,b) in seen:
            continue
        seen.add((a,b))
        result.append((a,b,label))
    return result


def controlled(point,redirects):
    # Fixed release structure only. No scores, numerical answers or query text.
    pairs = [(1,5,"client"),(5,13,"component ownership"),(13,4,"incident routing"),
             (5,28,"client policy"),(28,12,"implementation policy"),(12,10,"failure evidence"),
             (9,10,"regression"),(9,11,"other test"),(12,24,"verification"),(1,6,"migration"),
             (6,8,"rollback rehearsal"),(8,7,"staging"),(17,18,"inspection"),(18,19,"release deployment"),
             (19,20,"health"),(25,26,"end of drill"),(26,19,"permanent assignment"),
             (19,25,"temporary drill"),(22,23,"security review"),(15,16,"benchmark outcome"),
             (30,6,"migration documentation"),(31,18,"audit"),(32,1,"release scope"),
             (32,19,"deployment"),(32,21,"capacity"),(21,14,"shared allocation"),
             (32,22,"review"),(32,29,"neighbouring service"),(32,27,"maintenance"),
             (1,9,"concurrency"),(1,17,"candidate"),(1,3,"integration"),(19,2,"prior migration")]
    edges = []
    for start in range(0,point,32):
        edges.extend((start+a,start+b,label) for a,b,label in pairs)
        if start:
            for i in (4,19,29,32):
                edges.append((start+i,start+i-32,"prior release"))
            edges.extend([(start+14,14,"initial allocation"),(start+3,3,"integration configuration"),
                          (start+2,start-13,"earlier deployment")])
    return unique((resolve(f"m{a}",redirects),resolve(f"m{b}",redirects),label) for a,b,label in edges)


def provenance(graph,redirects,consulted):
    edges = [(k,resolve(f"m{i}",redirects),"source of summary") for k,n in graph.items()
             for i in n["Sources"]]
    edges.extend((resolve(a,redirects),resolve(b,redirects),"consulted during work")
                 for a,ids in consulted.items() for b in ids)
    return unique(edges)


def adjacency(graph,edges,reverse=True):
    result = {k:{} for k in graph}
    for a,b,label in unique(edges):
        result[a][b] = ("out",label)
        if reverse:
            result[b].setdefault(a,("in",label))
    return result


def distance(adj,starts):
    dist = dict.fromkeys(starts,0)
    queue = deque(starts)
    while queue:
        src = queue.popleft()
        for key in adj[src]:
            if key not in dist:
                dist[key] = dist[src]+1
                queue.append(key)
    return dist


def structure(graph,edges):
    adj = adjacency(graph,edges)
    degrees = list(map(len,adj.values()))
    remaining = set(graph)
    sizes = []
    while remaining:
        part = distance(adj,[next(iter(remaining))])
        sizes.append(len(part))
        remaining.difference_update(part)
    return dict(nodes=len(graph),edges=len(unique(edges)),isolated=degrees.count(0),components=len(sizes),
                largest=max(sizes),median=median(degrees),maximum=max(degrees),degree=sum(degrees)/len(graph))


def reach(adj,starts,point,case,redirects):
    if case in ("local","override","absent"):
        return None
    dist = distance(adj,starts)
    refs = targets(point,SOURCE.get(case,case),redirects)
    return max(dist[k] for k in refs) if all(k in dist for k in refs) else -1


class Navigation:
    def __init__(self,state,graph,adj,starts,arm):
        self.state,self.graph,self.adj,self.arm = state,graph,adj,arm
        self.known = set(starts)
        self.frontier = {}
        self.seen = set()
        self.trace = []
        self.searches = 0

    def guidance(self):
        if self.arm=="only":
            return GUIDE+"Read index IDs and follow relationships. You may make one broad initial search before reading."
        return GUIDE+(FREE if self.arm in ("free","outgoing","both") else NAV)

    def tools(self):
        result = [tool("read_memory","Read up to four known IDs. Each exposes nearby memories. "
                       "Direction in means the neighbour points to this record.",
                       ids=dict(type="array",items=dict(type="string"),minItems=1,maxItems=4))]
        if self.arm!="only" or not self.trace:
            result.append(tool("search_memory","Find starting points across memory. Returns titles and descriptions. "
                               "Use nextCursor with the same query for more results.",
                               query=dict(type="string"),cursor=dict(type="integer",minimum=0)))
        return result

    def card(self,k):
        b = self.graph[k]["Body"]
        return dict(id=k,title=b["Title"],description=b["Description"],visited=k in self.seen)

    def call(self,name,raw):
        try:
            args = json.loads(raw)
            if name=="search_memory":
                q,offset = args["query"],args.get("cursor",0)
                if self.arm=="only" and self.trace:
                    raise ValueError
                if not isinstance(q,str) or len(q)>1024 or type(offset)!=int or offset<0:
                    raise ValueError
                order = lexical(self.state,q) if set(re.findall("[a-z0-9]{2,}",q.lower()))-NOISE else []
                ids = order[offset:offset+3]
                self.searches += 1
                self.known.update(ids)
                result = dict(matches=len(order),cards=[self.card(k) for k in ids])
                if offset+3<len(order):
                    result["nextCursor"] = offset+3
                self.trace.append(dict(op="search",query=q,cursor=offset,ids=ids))
                return result
            ids = args["ids"]
            if name!="read_memory" or not isinstance(ids,list) or not 1<=len(ids)<=4 or not set(ids)<=self.known:
                raise ValueError
        except (TypeError,ValueError,AttributeError,KeyError):
            self.trace.append(dict(op="invalid",ids=[]))
            return dict(error="Use known IDs or an available search.")
        fresh = list(dict.fromkeys(k for k in ids if k not in self.seen))
        via = {k:self.frontier[k] for k in fresh if k in self.frontier}
        self.trace.append(dict(op="read",ids=ids,fresh=fresh,via=via))
        self.seen.update(fresh)
        docs = []
        for k in fresh:
            n = self.graph[k]
            links = []
            for other,(direction,label) in self.adj[k].items():
                if other not in self.known:
                    self.frontier[other] = k
                self.known.add(other)
                links.append(dict(**self.card(other),direction=direction,relationship=label))
            docs.append(dict(**self.card(k),content=n["Body"]["Content"],updated=n["Updated"],links=links))
        return dict(documents=docs,alreadyInContext=[k for k in ids if k not in fresh])
