"""Reconstruct the stored versions from one worker log and verify every snapshot."""
from hashlib import sha256
import json
from pathlib import Path
import sys

from evolution_cases import scenario
from evolution_report import graph, POINTS


def render(path, lineage=False):
    rows = [json.loads(line) for line in path.read_text().splitlines() if line.strip()]
    seed, worker = rows[0]["seed"], rows[0]["worker"]
    history, _ = scenario(seed, lineage)
    points = range(8,129,8) if lineage else POINTS
    replies = {r["event"]:r["reply"] for r in rows if r["kind"]=="practice"}
    assert worker != "none" and all((r["seed"], r["worker"]) == (seed, worker) for r in rows)
    versions = [r for r in rows if r["kind"] == "memory"]
    snapshots = {r["point"]: r for r in rows if r["kind"] == "snapshot"}
    windows = {r["point"]: r for r in rows if r["kind"] == "window"}
    ids = list(dict.fromkeys(v["id"] for v in versions))
    aliases = {key: f"M{i+1}" for i, key in enumerate(ids)}

    def link(key, revision=1):
        if key not in aliases:
            return key
        label = aliases[key]
        return f"[{label} v{revision}](#{label.lower()}-v{revision})"

    def stored(v):
        return {key: v[key] for key in ("id", "revision", "name", "payload", "sources")}

    def format_payload(payload):
        text = json.dumps(payload, indent=2, ensure_ascii=False)
        fence = chr(96)*4
        while fence in text:
            fence += chr(96)
        return fence+"json\n"+text+"\n"+fence

    current = snapshots[points[-1]]["current"]
    output = [
        f"# {worker} · history {seed}",
        f"[Raw log]({path.name}) · [Source exchanges](#source-exchanges) · [Versions](#versions)",
        "The labels identify documents within this history. Each JSON block contains the stored payload.",
        "## Final memory",
        " · ".join(link(k, v) for k, v in current.items()) or "No documents.",
        "## Development by window",
    ]
    table = ["| Exchanges | Starters shown | Recall calls | Documents | Revisions | Edges | Distinct citations |",
             "|---:|---|---:|---:|---:|---:|---:|"]
    for point in points:
        snap = snapshots[point]
        subset = [v for v in versions if v["point"] <= point]
        digest = sha256(json.dumps([stored(v) for v in subset], sort_keys=True).encode()).hexdigest()
        if digest != snap["digest"]:
            raise ValueError(f"Snapshot mismatch at {point}")
        selected = {v["id"]: v for v in subset if snap["current"].get(v["id"]) == v["revision"]}
        g = graph(selected)
        starters = ", ".join(aliases.get(s, s) for s in windows[point]["view"]["starters"]) or "—"
        recall = windows[point]["tools"].get("recall", 0)
        table.append(f'| {point} | {starters} | {recall} | {len(selected)} | {len(subset)-len(selected)} | {g["edges"]} | {g["coverage"]} |')
    output.extend(["\n".join(table), "## Versions"])
    for v in versions:
        key, rev = v["id"], v["revision"]
        output.append(f"### {aliases[key]} v{rev}")
        output.append(f'After {v["point"]} exchanges · `{v["name"]}` · `{key}`')
        if rev > 1:
            output.append("Previous version · "+link(key, rev-1))
        if rev < current[key]:
            output.append("Next version · "+link(key, rev+1))
        output.append(format_payload(v["payload"]))
        targets = [e["kind"]+" "+link(e["id"], current.get(e["id"], 1)) for e in v["links"]]
        output.append("Document links to final destinations · "+(", ".join(targets) or "none"))
        output.append("Source events · "+(", ".join(f"[{s}](#{s})" for s in v["sources"]) or "none"))
    output.append("## Source exchanges")
    if lineage:
        output.append("Live practice replies appear below. Other turns use scripted acknowledgements and local probe output.")
    else:
        output.append("The scripted foreground agent acknowledges each message. Probe entries include the local fixture output.")
    for i, (message, fixture) in enumerate(history):
        output.extend([f"### train-{i}", message])
        if f"train-{i}" in replies:
            output.append("    "+replies[f"train-{i}"].replace("\n","\n    "))
        if fixture:
            output.append(f"`{fixture}`")
    return "\n\n".join(output)+"\n"


if __name__ == "__main__":
    for name in sys.argv[1:]:
        path = Path(name)
        page = path.with_suffix(".md")
        text = render(path)
        if page.exists() and page.read_text() != text:
            raise ValueError(f"Published memory differs from the saved payloads in {path}")
        page.write_text(text)
