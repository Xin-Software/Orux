# Retrieval maintenance on Host

[Run 52974465234](https://github.com/Xin-Software/Orux/actions/runs/52974465234) used [ac483ec0](https://github.com/Xin-Software/Orux/commit/ac483ec0c20ac1e58def82ba0557e466d8552706).
The experiment used low reasoning effort. The default brain did not change.

## What changed

The native dialogue ledger holds the original exchanges and tool evidence.
Discovery windows select work from that ledger. They do not create another copy of the archive.
Existing personal documents hold scoped findings, revisions and links.
Both knowledge and Discovery records can supply overview cards.
Procedures and cues retain their separate contracts.

The maintenance policy lets Discovery search earlier experience within its window boundary.
An earlier citation requires delivered evidence from the active run.
The store checks eligibility again at write time.
The worker receives persistence status and error details for encode and remember.
It can link overviews to earlier records, revise them or skip routine exchanges.
The index shows up to three overviews and three raw exchanges.
It favours records with supporting links and hides replacements' predecessors within the candidate set.
The reader can follow links and request source events.

Full windows close at settlement. An optional timer can submit partial windows through the existing scheduler.
The worker also receives counts of searches, empty evidence sets and exchanges with repeated searches.
The live comparison uses full windows. The scripted test covers the timer and restart.

## Design

Each seed (501–503) uses 48 scripted Host exchanges with corrections, exceptions and a one-time tool result.
Each Discovery worker processes six windows of eight exchanges.
The previous policy uses the focused index. The experience control uses that index without Discovery.
Both readers use independent copies of each saved worker state.
Every question starts in a fresh conversation. The harness checks that recent history is empty.

The harness adds similar simulated incident reports after Discovery.
The archive sizes include the original 48 exchanges.
This tests interference during retrieval. It does not test sustained Discovery across the entire archive.
There are only three independent histories. Each size reuses the same eight questions per history.
One question tests arithmetic without memory. The other seven test operational memory.
The harness scores exact answers after trimming surrounding whitespace.
A number in a card or tool result can match by coincidence. Treat those diagnostics as approximate.

## Capacity

[The 100,000-exchange check](https://github.com/Xin-Software/Orux/actions/runs/52973871602) failed before inference with `retained_run_capacity`.
The [store](../../../src/Orux.Persistence.Sqlite/SqliteRunStore.cs) counts all runs.
[Admission](../../../src/Orux.Domain/Admission.cs) rejects new roots at 10,000 retained runs.
At 96 new runs per day, an empty ledger reaches that count in about 104 days without removal.
Additional runs shorten this interval. The live trials leave capacity for Discovery and questions.

## Results

Each size gives 24 answers per row. Each row includes 12 arithmetic controls. All controls passed.
The memory column excludes these controls. Recall counts cover all 96 questions.
Tokens per answer include foreground calls only. Seconds show median foreground latency without service startup.

| Policy | Discovery | Reader | 288 | 1,000 | 3,000 | 9,000 | Total /96 | Memory /84 | Tokens per answer | Recalls | Seconds |
|---|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| experience | none | luna | 12 | 9 | 9 | 8 | 38 | 26 | 1806 | 81 | 2.68 |
| experience | none | sol | 12 | 9 | 9 | 9 | 39 | 27 | 1787 | 82 | 2.60 |
| previous | luna | luna | 15 | 13 | 15 | 14 | 57 | 45 | 2201 | 76 | 2.98 |
| previous | luna | sol | 16 | 16 | 16 | 16 | 64 | 52 | 1866 | 53 | 2.67 |
| previous | sol | luna | 21 | 20 | 21 | 21 | 83 | 71 | 1768 | 42 | 2.69 |
| previous | sol | sol | 23 | 22 | 23 | 23 | 91 | 79 | 1781 | 48 | 2.45 |
| maintenance | luna | luna | 13 | 15 | 13 | 13 | 54 | 42 | 1833 | 68 | 2.79 |
| maintenance | luna | sol | 15 | 15 | 15 | 15 | 60 | 48 | 1961 | 77 | 3.00 |
| maintenance | sol | luna | 14 | 15 | 14 | 15 | 58 | 46 | 1826 | 67 | 3.02 |
| maintenance | sol | sol | 16 | 15 | 14 | 15 | 60 | 48 | 1880 | 76 | 2.91 |

The previous Sol worker gave both readers their highest scores at each size.
With that worker, maintenance lost 26 matched Luna answers and gained one. Sol lost 31 and gained none.
Both maintenance workers missed the probe build and Merlin deployment on every reader trial.
The Marsh owner also failed in 46 of 48 maintenance trials.
Scores changed little above 1,000 exchanges. This does not establish long-term stability.

Maintenance reduced simulated drill cards from 297 to 216 per row.
But the raw card limit fell from four to three.
With Sol Discovery, drills occupied 297 of 336 raw cards previously and 216 of 252 under maintenance.
The lower count gives little evidence of better ranking.

## Discovery cost and writes

These totals cover three histories per policy and worker. Both readers share each history.

| Policy | Worker | Tokens | Saved / attempted | Revisions | Saved writes citing multiple windows by bare ID |
|---|---|---:|---:|---:|---:|
| Previous | Luna | 180,458 | 13/31 | 0 | 0/5 |
| Previous | Sol | 201,471 | 51/68 | 10 | 0/12 |
| Maintenance | Luna | 123,316 | 11/14 | 0 | 5/6 |
| Maintenance | Sol | 292,671 | 16/48 | 6 | 2/2 |

Saved counts use SQLite versions. Maintenance returned 27 positive persistence receipts for 27 stored versions.
The previous policy did not return that flag. For individual previous writes, use returned revisions.
The multiple-window column counts only explicit bare training IDs that span different eight-turn windows.
It excludes prefixed addresses, implicit evidence and citations confined to one earlier window.

All 32 rejected Sol maintenance writes returned `evidence_unavailable`.
Of these, 31 used `event:` addresses and one used `experience:` addresses.
Recall accepts these addresses. The write contract requires bare event IDs.
Correcting the format alone cannot establish evidence eligibility.
Luna encountered two document conflicts and one invalid learning shape.
Maintenance stored one supersession and no supporting links. The live models rarely built an explicit hierarchy.

## Decision

Keep maintenance experimental. Use the previous Sol worker as the comparison for both readers.
Separate the citation contract change from ranking and guidance changes.
Expose a distinct citation field beside the Recall address. Keep delivery and eligibility checks.
Compare equal card budgets on new histories with ongoing Discovery.
Review run retention separately before testing longer service lifetimes.

## Reproduction

Run `python tests/benchmarks/retrieval_report.py benchmarks/retrieval-maintenance/2026-12-31-host/*.jsonl` from the repository root with Python 3.12.
The validator checks all 15 learning records and 960 answers.
The [Host workflow](../../../.github/workflows/retrieval-maintenance.yml) specifies the model matrix and scripted checks.
