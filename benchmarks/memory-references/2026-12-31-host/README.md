# Descriptive memory references on Host

[Host run 53018088189](https://github.com/Xin-Software/Orux/actions/runs/53018088189) used [780b4896](https://github.com/Xin-Software/Orux/commit/780b4896abdf164ddd757938244e51c84ce27158).
The default brain did not change. The two experimental settings for `ORUX_EXPERIMENT_INDEX` are `pointers` and `descriptive`.
Both use the same ranking, starter descriptions, retrieval instructions and available destinations.
Pointers keeps IDs, relationship types and available creation times. Descriptive adds destination titles and descriptions to these references.

## Memory contract

Use `encode` with name `orux.overview`, version 1 and a payload containing title, description and content.
Keep sources, links and revision controls outside the payload. Existing knowledge and findings retain their schemas.
Their scope and finding supply fallback labels. Original exchanges use excerpts from the request and reply.
Compacted ranges describe their endpoints. A link stores its destination ID and kind. The reader resolves labels at retrieval time.

An opened document can show links, source exchanges and adjacent revisions.
Open a revision with `open:revision:ID:NUMBER` or an exchange with `open:experience:NUMBER`.
Individual exchanges offer earlier and later eligible turns in the same conversation. Search results can supply IDs for opening.
References describe one level at a time. A preview does not authorise a citation.
The reader checks personal document ownership, evidence eligibility and the Discovery window boundary.
The directory limits each document to eight links, eight recent sources and adjacent revisions.
These limits bound the added context. A missing preview does not establish that the archive has no earlier evidence.

## Experiment

Three seeds use different values with the same task structure. The live readers use low reasoning effort.
The harness copies a closed database for every question and checks its SHA-256 before opening the copy.
Both readers and both presentations use the same saved state within each worker, seed and size.
Presentation order alternates across questions, readers and seeds. Each trial starts in a fresh conversation.
The scorer checks exact answers after trimming whitespace. Tokens include all foreground calls.
Time excludes service startup. Worker costs are separate and shared by both readers and presentations.

- The controlled graph uses four team records and a directory with four supporting links.
  A scripted worker writes the records through native Discovery. The user supplies the directory ID and requests link traversal.
  Each reader answers four questions per seed and presentation. The first target metric counts trials where the first followed document link was correct.
- The operational comparison uses six windows of eight scripted exchanges. Luna and Sol independently perform live Discovery.
  The runner adds similar simulated reports after Discovery to reach 288 and 9,000 exchanges.
  Each reader answers twelve questions per seed, size, worker and presentation.
  These include two controls, revision, scope, tool evidence, transfer, inheritance, direct facts, history and rationale.

The trace counts exact returned addresses used in later Recall calls. A keyword search can reach the same evidence through another route.
The first target measure excludes indirect keyword matches. Source, neighbour and revision calls are separate from document links.
The controlled graph measures directed navigation. The operational test measures spontaneous use on a small set of recurring tasks.
Neither measures continuous Discovery over thousands of real turns.

## Reproduce the scores

Run `python tests/benchmarks/reference_report.py benchmarks/memory-references/2026-12-31-host/*.jsonl` with Python 3.12 from the repository root.
Each file groups a worker and seed. The job field identifies its source log.
Use the six operational jobs from the first run.
For the three directory jobs use [run 53019242410](https://github.com/Xin-Software/Orux/actions/runs/53019242410) at [0ff6b5d5](https://github.com/Xin-Software/Orux/commit/0ff6b5d5c67e14a5add1081ca8b289a13c9b789a).
The initial directory used matching orders for assignments and links. It also used release numbers in raw starter text.
The replacement fixture independently shuffles assignments and link order. It checks that the correct number is absent from the initial index.
We excluded all 48 original directory answers from the scores. The operational jobs did not use this fixture.

The validator checks nine learning records, 624 answers and the matched database fingerprints.

## Directed navigation

| Reader | Presentation | Correct /12 | First link correct /12 | Recall calls | Foreground tokens |
|---|---|---:|---:|---:|---:|
| Luna | Pointers | 12 | 10 | 26 | 52,886 |
| Luna | Descriptive | 12 | 12 | 24 | 49,956 |
| Sol | Pointers | 12 | 8 | 28 | 56,190 |
| Sol | Descriptive | 12 | 12 | 24 | 49,903 |

Descriptions improved first-link selection from 18/24 to 24/24. Total foreground tokens fell by 8.5%.
The task named the directory and requested traversal. It measures link selection under explicit instruction.
Readers could also use search or receive automatic graph expansion. First-link selection is not a test of blind guessing.

## Operational questions

Both presentations share the same worker snapshot within each seed and size.
Wins and losses compare descriptive answers against matched pointer answers. Each row gives 72 matched pairs.

| Worker | Reader | Pointers | Descriptive | Wins | Losses | Pointer tokens | Descriptive tokens |
|---|---|---:|---:|---:|---:|---:|---:|
| Luna | Luna | 38 | 33 | 5 | 10 | 174,237 | 174,652 |
| Luna | Sol | 58 | 61 | 4 | 1 | 237,346 | 231,429 |
| Sol | Luna | 52 | 46 | 5 | 11 | 201,413 | 212,536 |
| Sol | Sol | 64 | 64 | 0 | 0 | 255,212 | 259,590 |
| Total | Both | 212 | 204 | 14 | 22 | 868,208 | 878,207 |

The net differences by seed were −1, −5 and −2. Luna lost eleven answers overall. Sol gained three.
The original Aurora pool question failed across all 48 operational trials.
Small numbers of histories and repeated tasks limit generalisation. These controls use the new worker and navigation capabilities.
They do not reproduce the entire earlier Progressive policy.

| Reference type | Pointer trials with a preview | Explicit follow | Descriptive trials with a preview | Explicit follow |
|---|---:|---:|---:|---:|
| Document links | 57 | 0 | 59 | 0 |
| Sources | 170 | 1 | 175 | 0 |
| Neighbours | 52 | 2 | 42 | 3 |
| Revisions | 68 | 0 | 73 | 0 |

Counts are trials with at least one matching address. The trace does not infer intent from keywords or alternative aliases.
Automatic graph expansion may already deliver a destination. Absence of an explicit follow does not establish that readers ignored the information.

## Worker behaviour

Luna used 83,886 tokens and stored 11 versions from 11 attempts. Sol used 182,989 tokens and stored 14 from 18 attempts.
Four Sol attempts cited unavailable evidence. The six snapshots contained one supporting link and three supersessions across stored versions.
Luna produced one current overview. Sol produced eight. Four revisions came from Sol.
These graphs offer few opportunities to test voluntary navigation.

## Decision

Keep the presentation experimental. Descriptions helped directed link selection but did not improve operational accuracy overall.
Test multiple candidate links with distinct historical and current evidence. Vary task wording without instructing traversal.
Measure which evidence automatic expansion supplies before attributing failures to the reader.
