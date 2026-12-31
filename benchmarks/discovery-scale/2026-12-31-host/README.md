# Discovery at 24 and 288 exchanges

31 December 2026

Keep experience accessible. Use the focused index for further trials. Fix cross-window
evidence handling before testing permanent retirement. These results do not justify
changing the default brain.

All 15 live jobs passed. They produced 924 answers, 30 storage rows and 288 completed
Discovery windows. Live inference used 2,039 calls and 3,285,093 tokens. Discovery used
1,445,539 tokens. The foreground comparisons used 1,839,554 tokens.

## Accuracy after 288 exchanges

Each model answered 12 questions on each of three histories. The baseline is common
to both window sizes. Each worker served both foreground models.

| Worker | Window | Full Luna /36 | Full Sol /36 | Compact Luna /36 | Compact Sol /36 |
| --- | ---: | ---: | ---: | ---: | ---: |
| None | — | 31 | 36 | — | — |
| Luna | 8 | 27 | 35 | 15 | 18 |
| Luna | 24 | 22 | 34 | 12 | 13 |
| Sol | 8 | 29 | 34 | 26 | 31 |
| Sol | 24 | 31 | 35 | 18 | 23 |

Across the same 288 worker-assisted comparisons, combined scored 247 and compact scored 156.
The best compact result used Sol every eight turns. This preserved 57/72 answers.
Experience alone scored 67/72. On inherited ownership, compact scored 3/24 and combined
scored 16/24. On the old deployment ID, compact scored 9/24 and combined scored 24/24.

## Repeated questions and cumulative cost

Each score uses the same six question positions for both models and three seeds.
Foreground tokens and recalls cover the main full-history arm at both checkpoints.
The final checkpoint includes the six additional questions. Each background cost
covers all three installations once. Alternative presentations and compact trials are excluded.

| Worker | Turns per window | At 24 /36 | At 288 /36 | Foreground tokens | Recall calls | Discovery tokens | Total tokens |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| None | — | 35 | 36 | 201,101 | 98 | 0 | 201,101 |
| Luna | 8 | 31 | 33 | 245,107 | 78 | 430,906 | 676,013 |
| Luna | 24 | 33 | 31 | 242,951 | 91 | 234,571 | 477,522 |
| Sol | 8 | 35 | 33 | 172,899 | 37 | 538,870 | 711,769 |
| Sol | 24 | 34 | 34 | 207,680 | 75 | 241,192 | 448,872 |

The experience control reached the ceiling on repeated questions. Two time points
cannot establish a sustained learning trend. The test includes many routine checks.

## Index comparison

| Presentation | Correct /48 | Foreground tokens | Recall calls | Card bytes | Arithmetic prompts with cards /12 |
| --- | ---: | ---: | ---: | ---: | ---: |
| Broad | 45 | 110,952 | 29 | 60,688 | 12 |
| Focused | 45 | 94,178 | 29 | 21,990 | 0 |
| Empty | 45 | 113,873 | 41 | 96 | 0 |

The focused presentation saved 15.1% of foreground tokens against broad on this subset.
The empty array requires two bytes per question. The test does not measure general relevance.

## Writes and evidence

| Worker | Window | Attempts | Committed versions | Requested revisions | Committed revisions | Cross-window attempts |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Luna | 8 | 30 | 18 | 7 | 1 | 9 |
| Luna | 24 | 23 | 10 | 10 | 0 | 8 |
| Sol | 8 | 94 | 60 | 43 | 13 | 29 |
| Sol | 24 | 31 | 21 | 6 | 0 | 7 |

All 178 observed tool outcomes said done. Only 109 returned a revision. The database
also recorded 109 versions. A completed tool workflow does not establish a committed write.
Of the remaining 69 calls, 53 cited training event IDs from multiple windows. None of
those 53 returned a revision. The experimental source check in PersonalLearning.SelectedSources
restricts explicit event IDs to the active window. Other validation failures could also apply.
The traces do not include complete rejection reasons. Do not remove evidence authorization.
Test verified references to earlier records and report machine-readable failure reasons.

## Storage

The full transcript projection measured 40,093 bytes after 288 exchanges.
The following values are means across seeds. The compact column is a logical projection.

| Worker | Window | Current records, three seeds | Compact bytes per installation | SQLite bytes per installation |
| --- | ---: | ---: | ---: | ---: |
| None | — | 0 | — | 31,364,437 |
| Luna | 8 | 17 | 6,057 | 37,034,667 |
| Luna | 24 | 10 | 4,150 | 34,063,701 |
| Sol | 8 | 47 | 8,103 | 38,401,365 |
| Sol | 24 | 21 | 5,211 | 34,525,184 |

A separate [scripted audit](https://github.com/Xin-Software/Orux/actions/runs/52968315870)
used seed 501 without Discovery. SQLite allocated 1,306,624 bytes at setup,
4,874,240 at 24 exchanges, 16,879,616 at 144 and 31,383,552 at 288.
At 288 exchanges, evidence_payloads used 12,029,952 bytes, model_evidence used
6,823,936 and operation_receipts used 5,832,704. These tables and their indexes
accounted for 78.7% of allocated space. See sqlite.json for the top 20 groups.
The audit uses scripted responses. Real workflows can have different storage costs.
Measure recovery and audit retention separately from cognitive memory.

## Design

[Host workflow](https://github.com/Xin-Software/Orux/actions/runs/52965545525)
at [16e85200](https://github.com/Xin-Software/Orux/commit/16e852000590c4845fd6a3ffc43cdd45b8e0b9a4).

Three seeds vary private facts within one synthetic scenario. Each installation receives
288 operator exchanges via the native service. The harness scripts the acknowledgements
and one real Host shell probe. This keeps training evidence consistent. Training does not
consume live model tokens. Live models perform Discovery and answer the scored questions.
All live requests use low reasoning effort. The harness selects the model by phase.
The default provider and default brain have no new model selection rule.

Each seed has five installations. One has no Discovery. The other four combine Luna
or Sol with windows of 8 or 24 eligible exchanges. Each worker processes its backlog
at 24 and 288 turns. The experiment measures window size and number of review calls.
It does not measure a wall-clock schedule or foreground contention.

At each checkpoint, both foreground models use independent copies of the same closed
installation. Each question starts a fresh conversation. Discovery remains paused while
testing. Foreground calls can use Recall. The worker can use Recall, Remember, Encode
and Consolidate. The scorer checks exact answers. No trial learns from another answer.

Six questions repeat at both checkpoints. Two expected answers change with new evidence.
The last checkpoint adds six more questions. The repeated set tests arithmetic, a corrected
pool, an old build reading, rule application, inherited ownership and an old deployment ID.
The intervening history includes routine reports, revised policies and temporary overrides.
The sample has three independent seeds. The many related questions are not independent trials.

## Experimental controls

Set `ORUX_EXPERIMENT_EXPERIENCE_BYTES=16384` to enable experience. Set
`ORUX_EXPERIMENT_WINDOW_TURNS` to a value from 1 through 24 for automatic Discovery intake.
Unset these settings for normal behaviour. The existing background control still governs
pause, admission and resource limits.

- Experience uses direct retrieval without a Discovery worker.
- Combined makes experience and learned records available.
- Compact uses `ORUX_EXPERIMENT_MEMORY=compact`. It excludes older, completed window
  members from the experimental transcript, keyword search and direct restoration.
  It also disables legacy dialogue search through Recall. The latest 24 completed
  members remain eligible. Pending, failed and unprocessed windows do not count as done.
  This is a reversible read policy. It does not delete data or guarantee erasure.
- Focused uses `ORUX_EXPERIMENT_INDEX=focused`. It removes common words before building
  starter cards. The broad control keeps the earlier presentation. Empty suppresses
  the experimental index. Other native reminders can still appear.
- At 24 turns per window, the index comparison uses the same four questions per seed
  and model. It tests arithmetic, a correction, an old tool result and a direct fact.

The reader combines the last 256 exchanges with up to 256 ranked full-text candidates
from the dialogue index. Only messages and replies have full-text coverage. A term that
appears solely in an older tool result can still require its exchange identifier or
a matching message. Search is bounded. The test checks the ninth exchange at turn 288.

## Measurement

The harness records calls, tokens, starter bytes, empty indexes and exact answers.
It records requested writes and returned outcomes. It counts committed versions,
revisions, evidence references and link types directly from the closed SQLite store.
Uncommitted attempts include any call without a corresponding new version. They are
not all proven validation failures. Evidence presence does not prove correctness.

Storage uses UTF-8 JSON payload sizes for the full exchange list and for the latest
24 exchanges plus current learned records, links and evidence IDs. These figures are
projections. The database measurement uses page count times page size and includes
runtime records, retained versions and indexes. It excludes separate WAL files.
The experiment does not reclaim SQLite pages. The number of learned records has no hard cap.

## Reproduce the summary

From the repository root run the following command.

```sh
python3 tests/benchmarks/scale_report.py benchmarks/discovery-scale/2026-12-31-host/*.jsonl
```

Each JSONL file identifies the Discovery worker and window size. The file for none
contains the baseline. Storage rows include both snapshots and incremental worker usage.
The report accumulates that usage once per installation. The same learned state serves
both foreground models. Do not charge the background work again for every index variant.
