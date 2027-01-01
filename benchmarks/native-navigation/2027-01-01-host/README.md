# Native memory navigation on Host

[Installation contract](../../../docs/architecture/native-navigation.md) · [Stage 3.18](../../graph-navigation/2027-01-01-host/README.md) · [Frozen memories](../../unified-memory/2026-12-31-host/README.md)

[Main matrix](https://github.com/Xin-Software/Orux/actions/runs/53135815932) · [Strict control](https://github.com/Xin-Software/Orux/actions/runs/53137238891) · [Reference agents](https://github.com/Xin-Software/Orux/actions/runs/53136144739)

## Scope

The experiment scores 2,592 trials across nine conditions, two readers and twelve history snapshots.
Three seeds supply two history lengths and two original memory authors.
Each of the twelve questions uses a fresh conversation and a private copy of its snapshot.
Each reader uses low reasoning effort and automatic output length. The evaluator permits six rounds of tool requests.
The questions include nine evidence tasks and three controls. Scoring requires an exact answer.

The main matrix used ad9bc1c4. The managed and cold baselines used 81ce2ddb.
The strict control used 56393293. Later changes after the main launch tracked delivered bodies through prompt reduction.
They also separated persisted associations from text and adjusted retention, telemetry and code structure.
The final implementation passed both scripted phases. The main matrix measures its pinned revision.

The Python evaluator retains the paged reference implementation. All other arms invoke native search and read workflows.
The evaluator selects exposed tools, adjusts navigation instructions and supplies the graph size.
For the outgoing control it removes incoming links and unwraps the tool response.
The wrapper difference limits direct comparisons of the two directional controls.

The original restricted arm allowed parallel calls in the first response.
In 24 trials a search followed another call in the trace.
We replaced the entire arm before scoring. The strict replay permits one initial call and removes search thereafter.
The main files retain the original traces. The strict directory contains the separate replay.
The report validates the archive, graph structure, order and starter IDs for each replacement.
Host shell receipt identifiers and timings can vary between replays. The snapshots are identical within each job.

## Controls

| Condition | Luna | Sol | Mean tokens for Luna and Sol |
|---|---:|---:|---:|
| Managed cold | 12/12 | 12/12 | 92 and 73 |
| Native cold | 11/12 | 12/12 | 824 and 747 |
| Managed with complete history | 70/72 | 72/72 | 1,633 and 1,609 |

Luna returned the correct number with extra text in its missed cold trial.
The four cold task forms cannot establish parity.
The complete history includes messages and shell output without scripted acknowledgements. It fits the model context.
Each history appears once per reader. The graph arms repeat each history for both original memory authors.
This comparison establishes the value of retaining available context. It cannot estimate performance beyond the context limit.

## Phase A

| Interface and graph | Luna /144 | Sol /144 | Total /288 | Stage 3.18 /288 | Mean tokens |
|---|---:|---:|---:|---:|---:|
| Paged reference | 81 | 131 | 212 | 214 | 4,635 |
| Original outgoing | 84 | 119 | 203 | 200 | 3,458 |
| Original bidirectional | 83 | 113 | 196 | 200 | 3,501 |
| Controlled, free | 97 | 131 | 228 | 239 | 4,267 |
| Controlled, prefer | 105 | 135 | 240 | 231 | 4,603 |
| Controlled, initial search only | 99 | 128 | 227 | 230 | 4,225 |

With free choice, controlled links gained 44 answers and lost 12 against the original bidirectional graph.
On the 122 newly reachable trials, accuracy rose from 44 to 73.
The controlled graph uses manually authored fixture relationships. Its performance provides a diagnostic reference.
Guidance gained 21 answers and lost nine against free choice. The previous experiment reversed this ordering.

## Phase B

| Discovery additions | Luna /144 | Sol /144 | Total /288 | Stage 3.18 /288 | Mean tokens |
|---|---:|---:|---:|---:|---:|
| Automatic only | 87 | 120 | 207 | 205 | 4,572 |
| Luna | 95 | 128 | 223 | 213 | 4,580 |
| Sol | 96 | 131 | 227 | 236 | 4,768 |

The separate scripted replay consults memory every fourth exchange. Automatic associations include consultations and summary sources.
Each model independently receives the active records and automatic links without questions or scores.
The evaluator validates proposals and loads each overlay into SQLite before Host starts.
The foreground uses the same preference guidance across all three graphs.
The benchmark does not exercise incremental maintenance by an autonomous Discovery service.

| Author | Proposed | Accepted | Maintenance tokens | Isolated at 128 turns /536 | Reachable /108 |
|---|---:|---:|---:|---:|---:|
| Automatic | — | — | — | 112 | 79 |
| Luna | 382 | 233 | 80,505 | 56 | 102 |
| Sol | 504 | 371 | 79,757 | 34 | 107 |

Luna gained 31 and lost 15 against automatic links. Sol gained 34 and lost 14.
Sol gained 20 and lost 16 against Luna. The models proposed different quantities of links.
The comparison mixes link quality, link count and inference variation.

Sol gained 16 of its 20 net answers on the 56 newly reachable trials.
Accuracy rose from 24 to 40 on those trials. Reachability includes starter evidence.
Link previews can also contain useful facts. The traces cannot isolate the causal effect of traversal.

Across the six snapshots at each checkpoint, automatic links scored 117/144 then 90/144.
Luna additions scored 124 then 99. Sol additions scored 127 then 100.
Task content changes with the checkpoint. The difference cannot establish a pure graph-size effect.

Readers followed links in 37 automatic trials, 57 Luna trials and 65 Sol trials.
Only three Sol-maintained trials included two or more hops. Of 100 link reads, 58 followed incoming associations.
The scored matrix consumed 11,119,011 foreground tokens. This excludes controls, superseded trials and maintenance.

Run the verifier from the repository root.

```sh
python tests/benchmarks/native_report.py benchmarks/native-navigation/2027-01-01-host
```
