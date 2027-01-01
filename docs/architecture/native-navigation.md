# Native memory navigation

Fresh installations use graph memory and size-based conversation history by default.
The coordinator skips subject inference and automatic memory previews.
It offers `read_memory`, `search_memory`, `remember`, `task` and `progress`.
Execution profiles control access to operational tools.
Optional Discovery processes windows of eight exchanges with recall and encode.

Explicit routes, external events and disabled history or recall prevent foreground graph navigation.
Public operator note APIs retain their owner checks. They remain separate from the graph.

## Immediate conversation history

The coordinator loads the newest eligible exchanges from the current conversation in chronological order.
Each exchange includes the operator message, local tool observations and reply.
The workflow value limit and the provider request budget replace the fixed 4,096-byte history allowance.
Instructions, tools, other context and the response allowance reduce the space available for conversation.

A task closure, recorded task or focus change, or 30-minute pause marks a transition.
The transition alone does not remove earlier exchanges.
Under pressure, Orux removes whole exchanges from the oldest end.
The compacted view counts displaced exchanges and supplies up to eight recent recovery IDs.
Use `read_memory` with one original ID and `sourceOffset=0` to recover eligible source evidence.
Follow `nextSourceOffset` until it returns null. A source page grants no edit receipt.

## Foreground use

Use `search_memory` with a query and optional nonnegative cursor. Repeat the query with the returned nextCursor.
The page contains up to three previews within the configured recall limit. Empty results count as searches.
The index uses SQLite FTS5 with title, description and content weights of three, two and one.

Use `read_memory` with one to four IDs from recent exchanges, displaced references, searches, writes or nearby memories.
The runtime checks each ID against the activation and resolves retirement redirects. It rejects an invalid batch before recording reads.
A preview does not grant a revision receipt. A full read includes the content, revision and described neighbours.
An incoming link retains its author's label. The reader sees at most 64 edge rows per memory before duplicate removal.
The reader can search again at any time.

The runtime tracks visited revisions separately from the latest admitted prompt.
It compares tool result digests and invocation IDs after context reduction. A displaced body can return on the next read.
Use refresh to repeat a body explicitly. A consultation means the prompt contained the result. It does not prove reliance.

Use `remember` with scope, finding and uncertainty. Cite only opened source IDs.
Operators can protect a local exchange with the remember flag on brain/send.
Explicitly protected memories resist replacement. A changed or excluded source can hide dependent content.

## Storage and recovery

The command transaction saves graph_nodes, graph_versions, graph_search and graph_edges together.
The graph stores semantic associations, provenance and consultations separately from the current text.
The writer accepts link proposals in the existing payload format. Native revisions omit embedded links.
The graph indexes both endpoints. It checks source visibility and the worker boundary before exposing neighbour descriptions.
Retirement reassigns associations, removes self-references and preserves a redirect. Expiry removes eligible retired payloads.
These rules do not erase operational logs or superseded revisions.

Graph writes use operation receipts and expected revisions. Graph reads record the activation and revision.
graph_known tracks supplied IDs. graph_access records result counts. graph_bodies tracks delivery without copying text.

## Reproduction

The behavioural reference is [Stage 3.18](../../benchmarks/graph-navigation/2027-01-01-host/README.md).
The native foreground runs callable workflows through Host. The evaluator restricts model access to the two retrieval tools.
It retains the paged relay control. It also controls guidance, reverse visibility and search availability in the intervention arms.
The benchmark restores the 3.15 snapshots and inserts each edge set into a private SQLite copy before startup.
The separate consultation replay and independent model proposals reproduce the original maintenance protocol.
They do not test autonomous scheduling, incremental maintenance or admission of live proposals.

Run these checks after building Orux.AI and installing the test prerequisites.

```sh
python tests/benchmarks/native_graph_smoke.py
python tests/benchmarks/graph_isolation.py
PHASE=A python tests/benchmarks/navigation_native.py
PHASE=B python tests/benchmarks/navigation_native.py
```

Use the dedicated Host jobs for live trials. Their workflows require explicit commit prefixes and matching path changes.
Use `[native-navigation]` for the matrix and `[brain-baseline]` for controls.
The matrix supports a subset such as `[native-navigation] only luna-601-64-A`.
The worker specifies the original archive author. Both readers evaluate every graph.
Run `python tests/benchmarks/native_report.py benchmarks/native-navigation/2027-01-01-host` to verify the stored comparisons.
