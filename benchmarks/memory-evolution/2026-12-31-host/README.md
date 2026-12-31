# Memory evolution on Host

[Host run 53023892862](https://github.com/Xin-Software/Orux/actions/runs/53023892862) used [bcf9fadd](https://github.com/Xin-Software/Orux/commit/bcf9fadd797c4b555d8465fabb785ad8cb538665).
This experiment uses the opt-in descriptive index. There are no runtime changes.

## Discovery context and capabilities

[ExperienceWindows](../../../src/Orux.Application/Exploration/ExperienceWindows.cs) supplies a window ID, origin, eight exchanges and up to three matching learned starters.
Each exchange carries its address, event ID, request, response and available local tool evidence.
The request, response and tool excerpts have limits of 1,024, 512 and 1,024 Unicode code points.
The starter query takes the first 120 code points of each message. The worker does not receive the entire graph.
The view also reports counts of searches, empty searches and events with repeated searches.
Scripted training uses acknowledgements and a read-only local probe. It does not teach the worker through the evaluation answers.

[The benchmark adapter](../../../tests/benchmarks/discovery_host.py) limits Discovery to Recall, Remember, Encode and Consolidate when available.
The worker can search prior evidence, open records, write an overview or revise a retrieved record.
The guidance permits skipping routine work. It does not prescribe a hierarchy.
[PersonalLearning](../../../src/Orux.Application/Learning/PersonalLearning.cs) checks that the worker read the current destination revision before linking.
Earlier source events require delivery in the active run. A starter alone cannot satisfy either condition.
The new harness records offered tool names, actual tool calls, starter IDs, exposed events, search counters and write errors.

## Design

The [scenario](../../../tests/benchmarks/evolution_cases.py) follows Larch through three releases.
Each seed uses different values under the same scenario structure.
All 96 exchanges settle through Host. Scripted operator sessions include one local tool observation per release.
After each group of eight exchanges the harness resumes Discovery, waits for completion and pauses the worker.
This tests incremental learning at controlled boundaries. It does not test concurrent production traffic or unsupervised scheduling.
Luna and Sol process independent histories. A third installation receives the same scripted history without Discovery.

After 32, 64 and 96 exchanges each question starts in a separate copy and a fresh conversation.
The harness verifies the database fingerprint before starting each reader. It discards probe state after each answer.

- Experience uses the no-Discovery installation.
- Independent uses the worker snapshot with document links removed from version payload metadata and the graph index.
- Linked retains the original worker snapshot.

Independent and Linked retain identical document IDs, revisions, payloads, evidence references and original history.
Temporal neighbours, citations and revision navigation stay available in both arms.
Independent isolates the retrieval effect of explicit document links. The worker could use relationships while creating both snapshots.
When no links exist the two readings can still differ through sampling.
The order alternates by seed, question and reader. Both readers use low reasoning effort.
Exact scoring expects a number or UNKNOWN. The eight tasks include one unanswerable control.
Repeated questions and shared scenario structure limit statistical inference.

## Run integrity

The first run stopped Luna seed 602 because it saw the same window twice.
[The replacement run](https://github.com/Xin-Software/Orux/actions/runs/53024813029) used [3e1adec8](https://github.com/Xin-Software/Orux/commit/3e1adec89ba83452abc220106b5414f73ffed77f).
The revised check accepts repeated presentations only when every delivery contains exactly the expected ordered events.
We replaced the whole interrupted history. All eight other jobs completed on the first run.
No scored job reported repeat presentations. The harness does not establish what caused the initial repeat.

## Actual memories

The pages preserve each version's payload, links and event IDs. They include the synthetic source text and local probe outputs.
The renderer verifies the digest of the ordered document payloads, identities, revisions and source lists after every window.
The local M labels identify documents within one page. Each final index links to the latest stored revision.

| Seed | Luna Discovery | Sol Discovery | No Discovery |
|---|---|---|---|
| 601 | [Versions and sources](luna-601.md) | [Versions and sources](sol-601.md) | [Raw trials](none-601.jsonl) |
| 602 | [Versions and sources](luna-602.md) | [Versions and sources](sol-602.md) | [Raw trials](none-602.jsonl) |
| 603 | [Versions and sources](luna-603.md) | [Versions and sources](sol-603.md) | [Raw trials](none-603.jsonl) |

In seed 602 Luna updated [one overview eight times including creation](luna-602.md#m1-v8).
Its final source list stopped at train-71. Its text still contains the release-three probe port 1683 from train-81.
Sol created [a handover record](sol-602.md#m10-v1) with two supporting links.
It points to [the candidate audit](sol-602.md#m9-v1) and [the staging context](sol-602.md#m7-v1).
The audit also links to [the checkpoint defect](sol-602.md#m8-v1).

## Current graphs across three histories

| Worker | Exchanges per history | Documents | Additional versions | Links | Isolated | Largest component | Depth | Distinct cited exchanges |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| gpt-6-luna | 32 | 6 | 3 | 0 | 6 | 1 | 0 | 44 / 96 |
| gpt-6-luna | 64 | 12 | 6 | 0 | 12 | 1 | 0 | 80 / 192 |
| gpt-6-luna | 96 | 18 | 11 | 1 | 16 | 2 | 1 | 122 / 288 |
| gpt-6-sol | 32 | 11 | 1 | 4 | 6 | 3 | 1 | 65 / 96 |
| gpt-6-sol | 64 | 18 | 5 | 7 | 9 | 5 | 2 | 125 / 192 |
| gpt-6-sol | 96 | 27 | 8 | 13 | 11 | 5 | 2 | 206 / 288 |

Depth is the maximum finite directed shortest-path length. Components ignore direction.
Links count stored destination IDs that still exist in the current document set. Automatic expansion may apply stricter revision checks.
Coverage counts distinct cited events in current records once per history. It does not measure correctness or usefulness.
No final history had identical payloads within its graph. Luna repeated one normalised title. This does not exclude semantic duplication.

Luna stored 29 of 35 writes across 36 windows. Sol stored 35 of 49.
Luna encountered three invalid shapes, two unavailable evidence sets and one invalid link.
All fourteen rejected Sol writes reported unavailable evidence.
Luna used 388,913 Discovery tokens and made 32 Recall calls. Sol used 495,068 tokens and made 48 calls.
Luna saw three starters in 15 windows. Sol saw three in 27 windows. All four permitted tools were available in every window.
Neither worker received prior search failures through training. Evaluation questions were isolated to avoid leaking answers.

## Citation audit

We counted each distinct four-digit value once per final document.
Eight of Luna's 18 documents contained at least one value missing from their direct source events (20 of 76 values).
Five of Sol's 27 documents had this gap (5 of 101 values).
All 25 appeared in other exchanges available at the time. This identifies incomplete direct citations, not fabrication.
The check covers literal codes only. It cannot verify causality or determine whether a linked document supports a claim.

## Accuracy and foreground cost

Each row covers three seeds, eight questions and three releases. Each release contributes 24 trials.
The final two columns show mean tokens per answer and median elapsed seconds excluding service startup.

| Worker | Reader | Arm | R1 | R2 | R3 | Total /72 | Tokens | Seconds |
|---|---|---|---:|---:|---:|---:|---:|---:|
| none | gpt-6-luna | experience | 19 | 20 | 19 | 58 | 2258 | 2.60 |
| none | gpt-6-sol | experience | 23 | 22 | 22 | 67 | 2740 | 2.59 |
| gpt-6-luna | gpt-6-luna | independent | 23 | 23 | 20 | 66 | 3936 | 3.55 |
| gpt-6-luna | gpt-6-luna | linked | 21 | 22 | 19 | 62 | 3931 | 3.65 |
| gpt-6-luna | gpt-6-sol | independent | 24 | 23 | 24 | 71 | 4557 | 3.66 |
| gpt-6-luna | gpt-6-sol | linked | 24 | 23 | 24 | 71 | 4284 | 3.09 |
| gpt-6-sol | gpt-6-luna | independent | 22 | 18 | 21 | 61 | 4004 | 3.78 |
| gpt-6-sol | gpt-6-luna | linked | 24 | 21 | 21 | 66 | 4076 | 3.08 |
| gpt-6-sol | gpt-6-sol | independent | 24 | 23 | 24 | 71 | 4751 | 3.76 |
| gpt-6-sol | gpt-6-sol | linked | 24 | 24 | 23 | 71 | 5238 | 3.80 |

The strongest change involved recovering the failing test behind a client's inherited serial-commit policy.
Without Discovery, Luna answered 0/9 correctly and Sol answered 4/9.
With Sol Discovery and links, Luna answered 8/9 and Sol answered 8/9.
Experience alone gave both models 9/9 on the original production pool question.
The scenario explicitly marks the initial value. This does not establish general historical reconstruction.

## Relationship effect

Across 288 matched pairs, Linked gained eight answers and lost seven against Independent.
Only 112 pairs came from snapshots with document links. Linked scored 107/112 against 102/112 for Independent in that subset.
The 176 remaining pairs had no links to remove. Linked scored 163/176 and Independent scored 167/176.
Those differences illustrate sampling noise. Link-bearing snapshots were not randomly selected.
No reader explicitly opened a returned document link by its exact address across 76 linked trials that exposed one.
Automatic expansion, starter selection or another search can still provide related material.

## Recommendation

Keep this experimental. Audit citations on revisions and compare bounded excerpts with complete overviews.
Measure automatic expansion separately from voluntary traversal. Add histories with actual foreground searches and tool-verified code changes.
Repeat with more independent scenarios before deciding whether to promote any policy.

## Reproduce

Run from the repository root with Python 3.12.

```sh
dir=benchmarks/memory-evolution/2026-12-31-host
python tests/benchmarks/test_evolution.py
python tests/benchmarks/evolution_report.py "$dir"/*.jsonl
python tests/benchmarks/evolution_archive.py "$dir"/{luna,sol}-*.jsonl
python tests/benchmarks/evolution_audit.py "$dir"/{luna,sol}-*.jsonl
```

The audit finds four-digit values missing from directly cited event text and probe outputs.
A missing value can appear in a linked document or derive from another observation. The check does not prove factual error.
