# Compaction and Discovery on Host

[Live matrix](https://github.com/Xin-Software/Orux/actions/runs/52880940688) · [Tested source](https://github.com/Xin-Software/Orux/tree/23d9f4677807e930f9e42edb212c35a18d1139f0/experiments/context)

This is an opt-in provider experiment. The default brain and the native Discovery scheduler did not change.
See the [experiment guide](../../../experiments/context/README.md) for configuration and retrieval.

## Main matrix

Both models ran the same four seeds per arm on dedicated Host accounts.
Each installation had 24 turns. Ten setup turns count towards costs. Fourteen questions require exact numeric answers.
The first 21 turns repeat the previous matrix. Two new questions cover rule application and a second tool check.
The application restarts before the first cross-session test. The adapter reopens the same archive.
The experiment uses low effort and automatic output length.

| Model | Arm | Total /56 | Controls /12 | Active /12 | Displaced /8 | Cross-session /16 | New /8 | Tokens | Extra generation tokens | p95 seconds |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| luna | managed | 32 | 12 | 12 | 8 | 0 | 0 | 46756 | 0 | 1.45 |
| luna | default | 23 | 11 | 8 | 4 | 0 | 0 | 334607 | 0 | 4.01 |
| luna | linked | 56 | 12 | 12 | 8 | 16 | 8 | 160479 | 0 | 4.51 |
| luna | extract | 56 | 12 | 12 | 8 | 16 | 8 | 185557 | 0 | 4.01 |
| luna | foreground | 52 | 12 | 12 | 8 | 12 | 8 | 174342 | 21724 | 7.88 |
| luna | background | 52 | 12 | 12 | 8 | 12 | 8 | 195525 | 23892 | 3.66 |
| luna | discovery | 54 | 12 | 12 | 8 | 14 | 8 | 213108 | 39953 | 4.01 |
| sol | managed | 32 | 12 | 12 | 8 | 0 | 0 | 45141 | 0 | 1.77 |
| sol | default | 26 | 12 | 8 | 4 | 2 | 0 | 396634 | 0 | 4.51 |
| sol | linked | 56 | 12 | 12 | 8 | 16 | 8 | 145903 | 0 | 3.57 |
| sol | extract | 56 | 12 | 12 | 8 | 16 | 8 | 172591 | 0 | 3.01 |
| sol | foreground | 56 | 12 | 12 | 8 | 16 | 8 | 175375 | 21917 | 9.31 |
| sol | background | 56 | 12 | 12 | 8 | 16 | 8 | 190261 | 22863 | 3.08 |
| sol | discovery | 55 | 12 | 12 | 8 | 15 | 8 | 206096 | 38180 | 3.96 |

Calls total 3,254 and tokens total 2,642,375. Extra generation tokens are included in total tokens.
Latency measures foreground elapsed time per turn, including synchronous compaction.
It excludes service startup, shutdown and any wait for the worker at shutdown.
The managed arm has same-thread history. It has no route to private facts from prior threads.
The default arm receives native tools. The experimental arms use restricted tools. This affects cost and accuracy.
All arms receive a synthetic read-only probe. The default dialogue contains replies but does not replay prior probe outputs.

The linked reference uses fixture metadata from stage 3.4. The four new arms derive titles from the operator text.
They use the same keyword index and a 4 KiB active history allowance. The index is outside this allowance.
Descriptions may contain actual values. The score does not isolate the benefit of the summary from search or index access.
The deterministic arm matched the curated reference across all seeds.
No scored call used restore_memory. Direct search and record reads also return evidence.
The original recovery tests cover paging and ordered traversal of nested references.
The 32 experimental archives reached depths three or four.
Two Luna setup turns returned ignored on the diagnostic log. These occurred in extract and discovery on seed 303.
Both transcripts kept the input and status. All scored questions have a recorded outcome.

The discovery arm performed 99 knowledge calls. It created 18 Luna and 23 Sol knowledge records.
Five Luna questions and eight Sol questions retrieved knowledge through model tools.
The archive still had 12 pending jobs across three installations at shutdown.
No worker reported an exception. This arm measures opportunistic availability during normal work.
The follow-up experiment below tests the separate time-window design.

## Limits

These are four runs of one short scenario template with varied values.
Observations within an installation are dependent. They do not establish general coding performance or a significant model difference.
The synthetic pressure test forces earlier displacement than a normal production window.
The benchmarks do not establish multi-user access controls, scale or native resource accounting.

## Time-window follow-up

[Independent process on Host](https://github.com/Xin-Software/Orux/actions/runs/52882196480) · [Source](https://github.com/Xin-Software/Orux/tree/20c1a949e6086bfa7da5ef6e6450099d95ddf088/experiments/context) · [Trial rows](windows.log)

Each seed supplied three successive pairs of synthetic experiences. A separate process polled every second.
The process saw the current knowledge and two newly compacted episodes per batch.
The evaluator waited for the atomic commit before asking a fresh managed agent to apply current knowledge.
Only the resulting facts and their provenance were supplied. The answering agent had no tools, transcript or previous replies.

| Model | Initial /4 | Corrected /4 | After exception /4 | Discovery tokens | Answer tokens |
|---|---:|---:|---:|---:|---:|
| Luna | 4 | 4 | 4 | 5,269 | 2,539 |
| Sol | 4 | 4 | 4 | 5,029 | 2,367 |

All eight archives started with two facts. Every correction revised the original key and added an unrelated fact.
The old numeric value disappeared from the current facts. The exception caused no additional revision.
The scorer checked literal values and revision counts. It did not independently judge every generated sentence.
The follow-up adds 48 calls and 15,204 tokens. It tests consolidation after completion, not the default brain.
It does not measure answers while a correction is still pending or the best polling interval.
