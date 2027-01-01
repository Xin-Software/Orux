# Stage 3.17 · Investigating persistent memory on Host

[Original matrix](https://github.com/Xin-Software/Orux/actions/runs/53070792514) · [602 replacement](https://github.com/Xin-Software/Orux/actions/runs/53071609746) · [601 replacement](https://github.com/Xin-Software/Orux/actions/runs/53071990807) · [Original graphs](../../unified-memory/2026-12-31-host/README.md)

The default brain remains unchanged. These benchmark tools operate inside the Host evaluation relay.
They use synthetic data only. Production authorisation, accounting and persistence for new tools remain untested.

## What changed

The operator prompt says relevant memories may appear automatically. The navigation text describes lookup syntax and cautions against trusting historical data.
It gives little guidance about incomplete results or changing the query.
We kept the primary brain instructions and benchmark role fixed.
The prompt variants change the navigation text. Each reader receives the same native starter IDs for each matched task.
No arm supplies additional starter bodies. The extent variants include the size of the accessible graph.

The harness replays scripted exchanges and restores 3.15 authored revisions and redirects at 64 and 128 turns.
It checks the archive digest, active count and database fingerprint, then copies each closed fixture before every trial.
Source timestamps and physical database order can differ across reconstructions.
All four repeated original questions matched the archived starter IDs.
We used a fresh conversation, low effort, automatic response length and six tool rounds before a final answer.
The relay handles all lookup results, including the control, using the active graph and native SQLite FTS5 weights.
The control keeps the original recall description. The relay returns direct JSON tool outputs.
Consequently, compare arms within this run. Production tool envelopes and execution costs can differ.

The [search implementation](../../../tests/benchmarks/investigation.py) defines the prompts, tasks and ablations.
Capability, benefit and investigate each add one independent prompt to the control.
Split uses investigative guidance with separate search and open tools. Extent adds counts and a continuation indicator.
Pages adds cursors, unopened counts and previously opened flags on memories and described links.
Semantic and hybrid replace explicit keyword search under the same paging interface.
They use text-embedding-3-small at 256 dimensions. Hybrid uses reciprocal rank fusion with offset ten.
Batch extends paged keyword search with up to three queries. It interleaves results and removes duplicate IDs.
Each call returns up to three memories. The model may issue multiple calls in one round.

## First attempts

The two readers each faced 144 trials per variant. The three synthetic histories share task templates.
Rows are paired observations. They do not represent independent projects or a general ranking of models.
Tokens measure mean foreground usage. Seconds cover the exchange after startup, including query embedding time.
A new ID means a returned document outside the starter list. Multiple distinct queries do not prove meaningful refinement.

| Variant | Luna | Sol | Total /288 | Mean tokens | Seconds | New ID | Multiple queries |
|---|---:|---:|---:|---:|---:|---:|---:|
| Control | 80 | 105 | 185 | 2,428 | 2.35 | 76 | 38 |
| Capability | 86 | 108 | 194 | 2,663 | 2.39 | 105 | 62 |
| Benefit | 78 | 102 | 180 | 2,314 | 2.31 | 62 | 30 |
| Investigate | 74 | 122 | 196 | 2,798 | 2.43 | 100 | 62 |
| Split | 80 | 117 | 197 | 2,999 | 2.71 | 105 | 80 |
| Extent | 74 | 119 | 193 | 3,664 | 2.92 | 113 | 117 |
| Pages | 89 | 129 | 218 | 4,793 | 3.09 | 140 | 114 |
| Semantic | 83 | 124 | 207 | 4,404 | 3.33 | 160 | 121 |
| Hybrid | 77 | 130 | 207 | 4,392 | 3.29 | 151 | 122 |
| Batch | 86 | 128 | 214 | 4,469 | 2.95 | 144 | 152 |

Pages gained 46 answers and lost 13 against control. Its gains by seed were 10, 9 and 14.
Control used memory on 214/216 supported trials and 48/48 implicit tasks.
Pages used memory on 216/216 supported trials and 48/48 implicit tasks.
Both used memory on 2/48 self-contained tasks.
Pages continued a search in 66 trials. It reached the round cap in 17 trials.
It repeated 486 returned IDs across 1,588 reads. Control repeated 128 across 803 reads.
The pages arm opened a previously returned link destination five times. This cannot establish motivation.

| Task | Control | Pages | Semantic | Hybrid | Batch |
|---|---:|---:|---:|---:|---:|
| Explicit /96 | 46 | 63 | 63 | 60 | 65 |
| Implicit /48 | 28 | 32 | 27 | 27 | 32 |
| Rejected deployment value /24 | 13 | 15 | 14 | 17 | 15 |
| Reuse /48 | 27 | 36 | 31 | 31 | 30 |
| Missing information /24 | 24 | 24 | 24 | 24 | 24 |
| Self-contained or override /48 | 47 | 48 | 48 | 48 | 48 |

The feedback prompt identifies a rejected obsolete value. It does not supply the replacement.
Under pages, the equivalent deployment task without that feedback scored 19/24.
These are independent prompts. They test immediate correction, without measuring durable learning.
Reuse tests select a regression case and apply a prior allocation rule to a different worker count.
All tasks request a number or UNKNOWN. Broader development behaviour remains untested.

| Discovery → reader | Control /72 | Pages /72 | Hybrid /72 | Batch /72 |
|---|---:|---:|---:|---:|
| Luna → Luna | 45 | 47 | 42 | 51 |
| Luna → Sol | 54 | 67 | 67 | 65 |
| Sol → Luna | 35 | 42 | 35 | 35 |
| Sol → Sol | 51 | 62 | 63 | 63 |

## Repeatability and limitations

Four tasks had independent second attempts under control, investigate and hybrid.
Each repeated subset contained 96 pairs. Correctness changed in 16, 15 and 18 pairs respectively.
Pages and batch lack independent repeats. The four-answer difference between them is inconclusive.
The initial matrix stopped two Luna jobs after provider rejections. We excluded both partial logs.
Replacement jobs reran every case in those cells. One batch feedback request returned HTTP 400 invalid_prompt.
We recorded it as an incorrect attempt with no returned usage. Batch achieved 214/287 among answered trials.
The final archive contains 3,168 attempts including the rejection.
Reported foreground tokens total 11,122,872. Index construction used 105,228 embedding tokens and explicit queries used 10,350.
These totals exclude interrupted jobs. Repeated index construction reflects fixture isolation.

Keep the current default. Test paging, opened indicators and duplicate suppression independently under equal token budgets.
Repeat the leading arms on new projects with realistic actions and time-separated corrective feedback.

## Verify

Each filename identifies the Discovery author, seed, checkpoint and reader in that order.
Each first row identifies the source archive and replay snapshot. Remaining rows contain the responses and search traces.

```sh
python tests/benchmarks/test_investigation.py
python tests/benchmarks/investigation_report.py benchmarks/memory-investigation/2027-01-01-host
```

The [workflow](../../../.github/workflows/investigate.yml) gates live jobs with the commit prefix `[host-investigate]`.
The [Host adapter](../../../tests/benchmarks/investigation_host.py) processes read-only memory requests inside the benchmark relay.
The [report](../../../tests/benchmarks/investigation_report.py) validates the matrix and recomputes scores.
