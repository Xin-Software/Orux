# Stage 3.13 · Memory evidence and retrieval on Host

[Live run](https://github.com/Xin-Software/Orux/actions/runs/53038656326) · [Native admission and presentation checks](https://github.com/Xin-Software/Orux/actions/runs/53039014207)

All nine jobs finished. The run used commit caf0a69af3c302fb5368e3a7837f5a80709aefe4.
The default brain stays unchanged. These experiments use ORUX_EXPERIMENT_INDEX with an eight-turn window and combined memory.

## Actual memory histories

Each page shows the stored payloads, version links, source IDs and training exchanges.
Labels such as M1 apply within one page. Each page links to its complete JSONL log.

| Seed | Luna Discovery | Sol Discovery | Experience only |
|---|---|---|---|
| 601 | [9 documents](luna-601.md) | [2 documents](sol-601.md) | [Log](none-601.jsonl) |
| 602 | [3 documents](luna-602.md) | [1 document](sol-602.md) | [Log](none-602.jsonl) |
| 603 | [13 documents](luna-603.md) | [4 documents](sol-603.md) | [Log](none-603.jsonl) |

## Experiment

Three synthetic Larch histories each span 128 exchanges and four releases.
Each release includes a local shell probe and two live practice questions.
Luna checks a staging assignment. Sol checks an undisclosed legal reviewer. Scripted acknowledgements cover the other exchanges.
Practice responses can differ across workers. Their retrieval activity reaches Discovery.
The 96 worker windows include 63 recorded searches and seven empty results.
The evaluator keeps all scored questions and replies outside training.

Each reader answers eight questions after releases two and four on private database copies.
The harness checks the same database fingerprint across the three policies for each worker, seed and checkpoint.
It rotates their order. Readers use low reasoning effort and automatic output length.
The experience control trains separately with the same prompts. It includes earlier exchanges and tool results.
This study does not establish parity with a managed agent or improvement over stage 3.12.

| Discovery | Retrieval | Luna /48 | Sol /48 | Luna tokens/answer | Sol tokens/answer |
|---|---|---:|---:|---:|---:|
| None | Experience | 36 | 45 | 2,507 | 3,127 |
| Luna | Automatic | 37 | 47 | 4,558 | 5,681 |
| Luna | Direct | 41 | 48 | 4,807 | 5,555 |
| Luna | Preview | 33 | 46 | 4,975 | 5,315 |
| Sol | Automatic | 44 | 48 | 4,127 | 4,130 |
| Sol | Direct | 43 | 48 | 3,982 | 4,372 |
| Sol | Preview | 37 | 48 | 4,096 | 4,056 |

Automatic uses lineage. It allows graph expansion on search.
Direct disables automatic expansion and retains full results with navigable links.
Preview also disables expansion. Search shows document identifiers, type, revision, title, description and an open address.
An exact document address returns the full document. Raw experience remains available.
After the live run, we excluded previews from read receipts and retained type names on cards.
We also separated source validation and response rendering for lint. We did not repeat paid trials after those edits.

| Retrieval | Correct /192 | After 64 /96 | After 128 /96 | Mean tokens | Mean seconds | Recall calls | Document bytes | Repeated documents | Repeated exchanges |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Automatic | 176 | 90 | 86 | 4,624 | 3.40 | 229 | 1,294,149 | 18 | 23 |
| Direct | 180 | 93 | 87 | 4,679 | 3.36 | 227 | 1,337,700 | 22 | 19 |
| Preview | 164 | 83 | 81 | 4,610 | 3.90 | 324 | 432,873 | 85 | 114 |

Direct gained nine answers and lost five against automatic expansion.
Preview gained six and lost 22 against direct retrieval.
The trace counted no explicit opens of exposed document links. Keyword searches could still find linked records.
The byte counts use compact JSON values for each field. They exclude field names, wrappers and replay in later requests.
Repetition counts use document ID, revision and presentation, or event ID within one answer.
Foreground token counts exclude training, subject selection outside the measured relay and Discovery.

Luna traced the serial policy to the correct regression test on 0/6 experience questions and 8/12 direct questions.
Sol scored 3/6 and 12/12 respectively.
Luna supplied the current candidate port for the undisclosed billing port on nine of 36 Discovery questions.
Luna correctly abstained on all six control questions. Sol always abstained on this task.
The repeated cases share three histories. Treat small differences as exploratory.

## Evidence

The previous union kept renewed citations in their original position.
The last 64 entries survive in the current document. The source directory shows the last eight.
The experiment prioritises explicitly renewed IDs and requires sources for window writes without external citations.
An earlier source requires actual delivery in that run. Opening an overview alone does not provide its underlying evidence.

| Worker | Versions | Final documents | Current edges | Final citation gaps | Previously cited gaps | Source IDs dropped across revisions | Discovery tokens | Practice tokens |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Luna | 49 | 25 | 6 | 12/94 | 0 | 28 | 736,384 | 147,184 |
| Sol | 49 | 7 | 3 | 51/161 | 49 | 119 | 591,892 | 115,843 |

The control used 60,840 practice tokens. Both workers produced 49 stored versions each.
Four Luna write attempts lack an observed tool response. The audit uses stored versions for write counts.
No stored link had a missing destination at creation. Every observed citation drop coincided with the 64-source limit.
[Sol 602 version 17](sol-602.md#m1-v17) retains work item 8520 from [train-0](sol-602.md#train-0).
Its current source list starts at train-64. The original exchange remains available through earlier revisions.

The audit checks unique four-digit values per document against the cited operator messages and fixture results.
It reports support from practice answers separately. Seven Luna gaps and two Sol gaps have such support.
Every final value appears somewhere in earlier training. This check cannot establish factual entailment, relevance or current validity.

## Recommendation

Keep direct full retrieval as the experimental comparison. Retain experience as the primary record.
Separate persistent provenance from the limited source list shown to readers.
Test scope confusion, automatic expansion and explicit navigation on more independent projects before promotion.

Run these commands from the repository root to verify the evidence.

```sh
python tests/benchmarks/test_lineage.py
python tests/benchmarks/lineage_report.py benchmarks/memory-lineage/2026-12-31-host/*.jsonl
```
