# Stage 3.18 · Navigating a memory graph on Host

[Live matrix](https://github.com/Xin-Software/Orux/actions/runs/53075080874) · [Receipt diagnostic](https://github.com/Xin-Software/Orux/actions/runs/53075380377) · [3.15 memories](../../unified-memory/2026-12-31-host/README.md)

All 24 jobs passed at 7ac009e8f2990932d7f7a7b3c6752cf85d223e0f. All 2,592 foreground attempts returned answers.
The default brain remains unchanged. Tools and new Discovery proposals run in the read-only evaluation relay.
Native Host supplies the operator context, replayed exchanges and shell results.
Production scheduling, authorisation, storage of new relationships and automatic maintenance remain untested.

## Methods

Each phase replays three histories with two original 3.15 authors at 64 and 128 exchanges.
Both readers use the same starter IDs, original authored revisions and retirement redirects.
Each trial starts with a fresh conversation and a fingerprint-checked copy of its job's database.
The harness checks the complete active body digest after each trial.
Independent replays have different timestamps. Eleven of twelve cross-phase body hashes differ.
A separate Host smoke replay showed that shell receipt IDs and durations changed while fixture output matched.
Treat comparisons within each phase as matched. Avoid assuming byte equality between phases.

We used the twelve 3.17 questions, low effort, automatic response length and six tool rounds before a final answer.
Each variant has 144 trials per reader across three related histories. These are repeated task templates.
We recorded exact matches. There were no provider rejections. The entire matrix used 11,583,618 foreground tokens.

## Phase A

The pages control retains the 3.17 interface, including complete keyword results.
All other arms use keyword search for three previews and read up to four known IDs together.
Read exposes the body and immediate neighbours with title, description, direction, relationship and visited state.
Previously supplied bodies stay in the context. Repeated requests can omit them.
Incoming links expose the original relationship in reverse traversal order without inventing an inverse label.

The controlled graph adds release-specific connections and provenance using the fixture structure.
It supplies no numerical answers in new labels. It encodes human knowledge about relevant connections.
Free and prefer differ in their navigation guidance. Only allows one optional initial search before reading.
The latter restricts further searches. Invalid calls return errors and cannot read unseen IDs.

| Interface and graph | Luna /144 | Sol /144 | Total /288 | Mean tokens | Searches | Link reads | Incoming | Trials with two or more hops |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Pages, original | 85 | 129 | 214 | 4,796 | 459 | 2 | 0 | 0 |
| Outgoing, original | 83 | 117 | 200 | 3,923 | 366 | 3 | 0 | 0 |
| Bidirectional, original | 81 | 119 | 200 | 3,854 | 356 | 9 | 6 | 0 |
| Controlled, free | 105 | 134 | 239 | 4,554 | 273 | 93 | 41 | 6 |
| Controlled, prefer | 99 | 132 | 231 | 4,473 | 240 | 124 | 63 | 7 |
| Controlled, only | 101 | 129 | 230 | 4,230 | 83 | 228 | 142 | 23 |

With identical free guidance, controlled links gained 46 answers and lost seven against original bidirectional links.
Preference gained 17 and lost 25 against free choice. Restricted navigation produced 45 invalid calls across 44 trials.
No repeated body requests triggered suppression in the navigation variants. Unit tests exercise this path.
A link read counts a first read of an ID first exposed through a neighbour.
Link previews themselves may answer a question. Link reads cannot establish the reason for the model's choice.
Depth counts first-discovery chains. It excludes revisits and links to previously known IDs.
The pages trace uses the narrower direct-open measure from the existing interface.

## Phase B

We ran a separate scripted native Host replay. Every fourth exchange requested recall using its own message.
The automatic graph adds summary-source links and the actual returned IDs from those consultations.
These associations show access only. The original 3.15 archive lacks historical consultation logs.
Neither phase uses evaluation answers or scored read traces to create links.

Each Discovery author independently received all active records and the same automatic links in one model request.
Neither saw the other author's proposals. Each could propose up to 60 useful associations.
The relay checked endpoints and excluded self-links, duplicate pairs and invalid or numeric labels.
These checks cannot guarantee factual accuracy. Workers could add links only.
Both readers used navigation preference on all three graphs.

| Graph | Luna /144 | Sol /144 | Total /288 | Mean tokens | Searches | Link reads | Incoming | Trials with two or more hops |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Automatic | 84 | 121 | 205 | 4,761 | 307 | 67 | 31 | 3 |
| Luna additions | 87 | 126 | 213 | 4,800 | 291 | 87 | 48 | 2 |
| Sol additions | 100 | 136 | 236 | 4,830 | 242 | 120 | 54 | 4 |

Sol gained 41 answers and lost ten against automatic links. Gains by seed were 16, 6 and 9.
Luna gained 29 answers and lost 21. Sol added more links, so this comparison mixes quantity and quality.
Luna proposed 426 links. We accepted 268 at a cost of 80,912 tokens.
Sol proposed 499 links. We accepted 366 at a cost of 79,747 tokens.
These are totals for twelve maintenance passes per author, excluding reader cost.

### Actual navigation

In [Luna 602 at 64 turns](luna-602-64-B.jsonl), Sol proposed two edges.
The first connects m37 to m45 through “submits through”. The second connects m45 to m36 through “inherits incident route”.
Luna searched once, read m37 and m60, then read m45 and m36 in succession.
It returned pager 3394. The automatic arm also answered correctly. The Luna additions arm returned UNKNOWN.
The trace illustrates traversal without establishing that these links were necessary.

## Connectivity

These totals combine six separate graphs at 128 exchanges. Components use undirected connectivity.
The largest column sums each graph's largest component. The maximum degree is the largest across all six.

| Overlay | Active nodes | Directed edges | Isolated nodes | Components | Largest sum | Maximum degree |
|---|---:|---:|---:|---:|---:|---:|
| Original | 536 | 24 | 500 | 512 | 21 | 3 |
| Controlled | 536 | 967 | 2 | 14 | 517 | 13 |
| Automatic | 536 | 741 | 112 | 121 | 409 | 15 |
| Luna | 536 | 909 | 52 | 62 | 468 | 15 |
| Sol | 536 | 948 | 39 | 51 | 478 | 15 |

At both checkpoints combined, 108 supported question and graph pairs have reference IDs.
All canonical records were reachable from the starters in 47 original and 108 controlled pairs.
Automatic reached 79, Luna 95 and Sol 107. This includes distance zero.
Distance measures the maximum shortest path to a required record. It ignores other valid sources and extra searches.
Comparable reachability does not imply equivalent accuracy. No direct measure isolates the effect of descriptions versus traversal.

## Verification and next comparison

Filenames give original author, seed, checkpoint and phase. Each file contains the graph statistics and both readers' traces.
Phase B files also contain consultation IDs, validated new links and maintenance usage.
The [navigation module](../../../tests/benchmarks/navigation.py) reconstructs the overlays.
The [Host harness](../../../tests/benchmarks/navigation_host.py) contains both foreground and Discovery instructions.

```sh
python tests/benchmarks/test_navigation.py
python tests/benchmarks/navigation_report.py benchmarks/graph-navigation/2027-01-01-host
```

Test unrestricted reading on independently maintained graphs. Match edge counts, vary preview detail and keep an equal token budget.
Include unseen projects and real consultation histories before any promotion.
