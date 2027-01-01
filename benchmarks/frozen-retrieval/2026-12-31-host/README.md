# Stage 3.16 · Foreground retrieval on frozen graphs

[Host run](https://github.com/Xin-Software/Orux/actions/runs/53058201303) · [3.15 sources, actual memories and controls](../../unified-memory/2026-12-31-host/README.md)

The experiment changes the benchmark relay only. Keep the default brain unchanged.
The run used commit efc8f9ff1210e111c464ef41fe3341cf125d29cc.
It produced 1,692 scored answers across three synthetic histories.
Each history has two Discovery authors, two checkpoints and two live readers.
Repeated questions share evidence. Treat these results as paired observations across three histories.

## Replay and context

The archive contains authored revisions and redirects at window boundaries. It lacks complete database files.
We replayed the scripted exchanges and shell probes through Host without Discovery.
We restored the latest archived bodies and redirects for each checkpoint and checked their equality.
This preserves retrieval content. Source timestamps, physical row order and operational history can differ.
All 108 original native starter lists matched in order.
Each reader used a fresh conversation and a private, fingerprint-checked copy.
Recent turns and compaction references were empty. Native recall remained available in every graph trial.
The relay changed only the operator's memory index. It used low effort and automatic output length.
The byte cap applies to expanded starters alone. It does not bound later tool results.

## Primary comparison

Each reader answered nine questions for each worker, seed and checkpoint.
Tokens are mean foreground relay tokens per answer. Time measures the exchange after Host startup.
Both exclude embedding preparation. These synthetic timings do not estimate production latency.

| Starter policy | Luna /108 | Sol /108 | Total /216 | Tokens | Seconds | Trials using recall |
|---|---:|---:|---:|---:|---:|---:|
| Native | 73 | 87 | 160 | 2,305 | 2.53 | 193 |
| Semantic | 76 | 92 | 168 | 2,518 | 2.70 | 192 |
| Hybrid | 80 | 92 | 172 | 2,691 | 2.71 | 195 |
| Hybrid with recency and links | 82 | 96 | 178 | 2,659 | 2.70 | 198 |
| Same ranking with expanded starters | 84 | 102 | 186 | 2,201 | 1.92 | 60 |
| Oracle | 102 | 108 | 210 | 1,161 | 1.79 | 56 |

Native uses three weighted SQLite FTS5 matches. The first three cards show titles and descriptions.
Semantic uses text-embedding-3-small at 256 dimensions on title, description and content.
We removed the common response suffix from embedding queries. Native uses the original prompt and its existing stop words.
Hybrid sums reciprocal ranks with offset ten.
The graph variant increases scores by up to 25% using the last source sequence.
It adds 35% of each leading six node's hybrid score to its outgoing neighbours.
Expanded supplies up to six complete cards within 4,096 serialized bytes.
Those cards include source sequence and described links. Mean card bytes rose from 657 native to 3,218 expanded.
The oracle supplies complete active records from known source positions after redirect resolution.
It supplies no answer labels. An empty index signals the unsupported case, so this is a diagnostic ceiling.

| Discovery → reader | Native /54 | Expanded /54 | Oracle /54 |
|---|---:|---:|---:|
| Luna → Luna | 38 | 44 | 52 |
| Luna → Sol | 42 | 50 | 54 |
| Sol → Luna | 35 | 40 | 50 |
| Sol → Sol | 45 | 52 | 54 |

Expanded gained 37 answers and lost 11 against native. Gains by seed were 6, 3 and 17.
Native scored 168 in 3.15 and 160 here. Identical starter IDs do not guarantee identical live answers.
The earlier managed reader with complete supplied history scored 54/54 for each model.

## Retrieval and error analysis

Across 96 supported questions, native returned all canonical records in its first three results 64 times.
Semantic achieved 56, hybrid 68, temporal alone 64 and temporal with links 64.
Temporal alone was an offline ranking comparison. Canonical records exclude alternative summaries containing equivalent evidence.
Expanded exposed outgoing starter links in 74 trials. Only two recall targets matched known link destinations.
A match does not prove that the link caused the choice.

The numeric diagnostic checks answer values or both operands for capacity.
It reconstructs source text and fixture values, excluding operational metadata and distractor numbers.
A visible number cannot prove correct attribution or complete reasoning evidence.

| Errors | Value absent from active graph | Outside offered and read records | In unopened body | Visible |
|---|---:|---:|---:|---:|
| 3.15 retirement applied | 0 | 22 | 11 | 15 |
| Native replay | 0 | 24 | 12 | 20 |
| Expanded | 0 | 8 | 0 | 22 |
| Oracle | 0 | 0 | 0 | 6 |

Expanded improved rationale from 4 to 14 and ownership from 10 to 17 out of 24 each.
Inception history fell from 24 to 22. Candidate probe accuracy fell from 24 to 23.
All six oracle errors came from Luna. One included the correct number with extra text.

## Longer archives

| Added unrelated drills | Native | Expanded | Mean tokens, native → expanded |
|---|---:|---:|---:|
| 512 | 67/108 | 85/108 | 2,207 → 2,698 |
| 2,048 | 60/72 | 67/72 | 2,045 → 1,883 |

The 512 condition repeats the nine questions at 128 exchanges.
The 2,048 condition uses six questions including three earlier release lookups. Do not compare percentages across the two sets.
The managed control saw only complete recent lines within 4,096 bytes. We ran it once per seed and reader.
It answered 6/36 correctly, all unsupported cases. Every requested historical fact was outside that suffix.
This tests access after eviction. It does not measure native model context exhaustion or managed summarisation.

In [Sol 602](sol-602-128-long.jsonl), both expanded readers saw m19 and the R4 production summary.
Sol returned the current pool 7086. Luna opened m19 and returned the old pool 9780.
The current summary explicitly said that the permanent move superseded earlier pools.

The run used 3,768,227 foreground tokens and 632,643 embedding tokens.
The latter include repeated indexing across independent fixtures. The primary set used 53,940 embedding tokens.
No embedding cache, incremental update cost or end-to-end production latency was tested.

## Reproduction

Run these checks from the repository root.

```sh
python tests/benchmarks/test_frozen.py
dir=benchmarks/frozen-retrieval/2026-12-31-host
python tests/benchmarks/frozen_report.py "$dir"
python tests/benchmarks/frozen_diagnostics.py "$dir"
```

The [workflow](../../../.github/workflows/frozen.yml) gates live runs by commit prefix.
Use the prefix `[host-frozen] all ` for both matrices.
Each JSONL file records the author, seed and checkpoint. Long files contain the 2,048-drill condition.
The other 128 files also contain the 512-drill condition.
The report checks source digests, checkpoint references, trial completeness, fingerprints, scoring and expanded budgets.

Next compare native ranking and hybrid ranking at identical byte budgets with identical card formats.
Separate content, count, chronology and links. Include realistic managed compaction and unseen projects before promotion.
