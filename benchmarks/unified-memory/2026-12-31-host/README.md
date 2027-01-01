# Stage 3.15 · Unified memory on Host

[Architecture and consolidation review](../../../docs/architecture/unified-memory.md) · [Corrected live run](https://github.com/Xin-Software/Orux/actions/runs/53050869123) · [Isolation and scale](https://github.com/Xin-Software/Orux/actions/runs/53051202852)

The experiment leaves the default brain unchanged. Keep automatic retirement experimental.
Sol reduced the active graph considerably. Neither worker improved aggregate accuracy over the unmanaged graph.

## Actual memories

Each page contains stored summary bodies, described links, redirect targets and the source prompts with fixture output.
The raw logs include per-question cards, opened IDs, model answers, expected values, tokens and snapshot fingerprints.
A page records the latest revision after each window. Within-window intermediate revisions can be absent.

| Seed | Luna Discovery | Sol Discovery | No worker |
|---|---|---|---|
| 601 | [141 active](luna-601.md) | [46 active](sol-601.md) | [128 active](none-601.jsonl) |
| 602 | [132 active](luna-602.md) | [44 active](sol-602.md) | [128 active](none-602.jsonl) |
| 603 | [129 active](luna-603.md) | [44 active](sol-603.md) | [128 active](none-603.jsonl) |

## Design

The nine corrected jobs used 2cac9739c9802d1960fca2fe57313bbc7bac2ff7.
A subsequent edit removed an unused import. The identical foreground task generator supplies three histories across four releases.
Each history contains 128 scripted exchanges, four shell probes and a second project with a similar port setting.
The graph captures each eligible exchange at settlement. Context compaction refers to the existing ID.
Both live workers ran independently at low effort, with a pause and drain after each eight-turn window.
We simulated an eight-day delay by adjusting new source timestamps in closed disposable fixtures.
Operational timestamps were unchanged. No production clock override exists.

We scored nine questions at 64 and 128 exchanges with each reader in a fresh conversation.
The worker never saw evaluation answers. Each question ran on a separate, fingerprint-checked database copy.
The retained arm reactivated all retired originals and rebuilt their search entries on a disposable copy.
It kept the same authored memories and checked every payload for equality.
The forget arm used native redirects. Its retired bodies remained in the recovery period.
Paired trials measure foreground visibility after maintenance. They cannot isolate effects of retirement during training.
A separate native test covered expiry and removal of a retired graph payload.

The managed-history comparison supplies the complete historical messages and shell outputs in one prompt.
It omits scripted acknowledgements and removes their instruction suffix. The history fits comfortably in context.
This is a full-information reference. It provides no evidence about a managed agent beyond its context limit.
Cold tasks use identical, self-contained questions and new sessions without persistent history.

## Corrected scores

Each cell gives exact matches and mean foreground tokens. Inference used automatic output length.

| Configuration | Luna | Sol |
|---|---:|---:|
| Managed cold | 12/12 · 90 | 12/12 · 72 |
| Orux cold | 9/12 · 768 | 11/12 · 878 |
| Managed with supplied history | 54/54 · 1,618 | 54/54 · 1,603 |
| Unmanaged graph | 43/54 · 1,895 | 45/54 · 1,901 |
| Luna Discovery, originals restored | 40/54 · 1,915 | 45/54 · 2,049 |
| Luna Discovery, retirement applied | 41/54 · 1,976 | 44/54 · 2,457 |
| Sol Discovery, originals restored | 38/54 · 2,052 | 46/54 · 2,485 |
| Sol Discovery, retirement applied | 35/54 · 2,204 | 48/54 · 2,906 |

Luna returned the correct number with the suffix “slots” twice on cold questions.
Accepting that suffix would yield 11/12 for Luna. Both readers missed a reversal of a prior change.
The cold comparison has only four task forms. It cannot establish equivalence.
The relay measures foreground responses separately from Discovery. It excludes any separate subject inference.

| Worker | Source nodes | Authored identities | Retired | Active | Outgoing links | Worker tokens |
|---|---:|---:|---:|---:|---:|---:|
| Luna | 384 | 42 | 24 | 402 | 2 | 210,347 |
| Sol | 384 | 70 | 320 | 134 | 22 | 322,850 |

Sol reduced the active count by 65.1% relative to the original 384 nodes. Luna increased it by 4.7%.
Full state database sizes were approximately 15.2 MB unmanaged, 16.9–17.2 MB with Luna and 17.7–18.0 MB with Sol.
These sizes include runtime records, worker activity, search indexes and recoverable versions.

Restoring all originals scored 169/216. Applying retirement scored 168/216, with 14 gains and 15 losses.
Mean tokens increased from 2,125 to 2,386. The pooled results share seeds and questions.
Rationale failures dropped from 20 to 12. Capacity calculation failures increased from one to eight.
No reader supplied a port for the undisclosed billing service across the corrected history trials.
The traces recorded no explicit navigation to a destination previously seen as a document link.
Readers may find the same destinations through another search.

## A concrete regression

In [Sol history 602](sol-602.md), m19 sets the R1 production pool to 9780.
The instruction in m51 changes it to 9394. Sol retained 9394 in the R2 release summary after 56 exchanges.
At 64 exchanges, both readers answered 9780 with retirement applied.
The index offered m19. Luna answered directly and Sol opened only m19.
With originals restored, Sol opened m51 and answered correctly. Luna abstained.
See the four current-pool rows in [the trace](sol-602.jsonl).

Across all six final graphs, each history retained its 58 distinct four- or five-digit identifiers somewhere in active content.
The audit excludes graph IDs and relationship metadata. It checks literal retention only.
It cannot prove that a claim is current, correctly scoped, supported by its listed sources or retrieved successfully.

## Initial run and correction

[Initial memories and logs](initial/) · [Workers](https://github.com/Xin-Software/Orux/actions/runs/53048956310) · [Control reruns](https://github.com/Xin-Software/Orux/actions/runs/53049391710)

Three control jobs initially stopped because the trace accessed an absent index in the cold arm.
We reran those jobs with the ordinary meter. The first completed matrix contains 696 scored answers.
Legacy tool instructions requested event IDs and described different payload fields. The workers retired no originals.
They reported 120 observed write errors and 40 confirmed writes. The visibility comparison had no treatment.
We preserved those data separately and reran all nine jobs with matching experimental tool contracts.
The corrected matrix contains another 696 answers, 115 confirmed writes, 26 observed write errors and two unobserved outcomes.
The remaining write errors request a current memory read. Do not pool the two matrices.

## Scale and verification

[Scale measurements](scale.json) cover 18 scripted lookups at six sizes between 96 and 35,040 synthetic nodes.
One eligible exchange supplies shared provenance. The largest fixture occupied 22.5 MB with its operational baseline.
Each timing covers one entire scripted turn. The first query also encounters cold startup costs.
These timings cannot predict production latency or the annual size of an active installation.

Run from the repository root.

```sh
python tests/benchmarks/test_graph_report.py
dir=benchmarks/unified-memory/2026-12-31-host
python tests/benchmarks/graph_report.py "$dir"/initial/*.jsonl
python tests/benchmarks/graph_report.py "$dir"/*.jsonl
```

## Recommendation

Keep the unmanaged graph as a control. Investigate current and historical selection before tuning age thresholds.
Compare short and long candidate records under the same token budget.
Measure answers with the correct record supplied directly, then measure retrieval separately.
Keep irreversible collection disabled outside isolated tests until protection, recovery and long-duration behaviour qualify.
