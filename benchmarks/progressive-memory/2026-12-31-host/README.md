# Progressive memory on Host

The experiment uses the existing Recall grant and delivery receipts.
The default policy stays unchanged.

## What the reader sees

The previous policy mixes raw cues and learned findings.
Maintenance adds source addresses and links to overview cards.
Progressive moves links and evidence to the retrieved document.
It uses the same six-card limit as Maintenance, with up to three entries of each kind.
The title and description can include the answer. The reader need not open every card.

Recent exchanges keep their original messages, replies and tool evidence.
The existing compaction path supplies a range or an individual reference.
The progressive reader can use `recall(query="open:experience:12:19")` to see the children of a range.
It can open one child or use `search:keywords` for another subject.
Opening an address disables semantic search and automatic graph expansion.
The reader can follow document links or use `open:event:ID` for a source.
A direct document lookup still uses the native Recall selection and may return additional matches.

The progressive ranking step adds an early page of keyword matches to the ranked and recent pages.
It keeps one candidate per message template on the first page. Numeric words act as placeholders.
This reduces repeated reports. It can also hide different numeric values within the same template.
The benchmark places important evidence early. This favours strategies that preserve early matches.

Discovery can cite an individual experience address, an event address or a bare event ID.
The application resolves addresses before it checks window membership or prior delivery.
It rejects range addresses as citations. The reader can expand them to inspect individual records.
The existing store retains revisions, links and evidence. The experiment adds no duplicate archive.

## Method

The three seeds use different values and the same task structure.
Each seed starts with 48 scripted Host exchanges including a one-time local tool result.
Two routine slots now hold a decision, a failed test and an indirect dependency.
Each live worker processes six windows of eight exchanges.
Both readers use separate copies of each worker snapshot. The history of the current conversation starts empty.

The harness adds simulated incident reports after Discovery to reach 288, 1,000, 3,000 and 9,000 exchanges.
Each reader answers twelve questions per size per seed. The answer must match exactly after trimming whitespace.
The original eight questions remain. Four additions cover abstention, the original probe port, historical state and decision rationale.
The rationale question asks for a test number through an indirect dependency. It tests evidence recovery, not free-form explanations.
The controls are arithmetic and an undisclosed fact.
Reported foreground tokens include all foreground model calls. Discovery tokens cover the three shared snapshots separately.
The runner uses low reasoning effort. It exposes Recall for foreground questions. Training alone uses a scripted shell probe.

The same cases recur at each size. Treat the differences as descriptive.
The live runs test retrieval interference after Discovery. They do not simulate continuous learning over thousands of exchanges.
The scripted checks separately cover compaction, restart, exclusions, citation delivery, revision and link traversal.

[Host run 53009994232](https://github.com/Xin-Software/Orux/actions/runs/53009994232) used [9dfe0ee9](https://github.com/Xin-Software/Orux/commit/9dfe0ee9113be0d3f1dff6e10f1248bf15f7ff71).
Run `python tests/benchmarks/progressive_report.py benchmarks/progressive-memory/2026-12-31-host/*.jsonl` with Python 3.12 from the repository root.
The validator checks 24 worker or control snapshots and 2,304 answers.
Each file contains one seed, one policy and both readers. The job field identifies the source log.

## Results

Experience and Navigation disable Discovery. Navigation uses the progressive reader.
Previous uses the focused index. Maintenance retains the earlier six-card design.
Progressive combines the new reader, simplified Discovery guidance and the corrected reference contract.

Original covers the eight earlier questions on these new snapshots.
Memory excludes both controls. Each archive size contributes 36 answers per row.

| Policy | Worker | Reader | All /144 | Memory /120 | Original /96 | 288 | 1,000 | 3,000 | 9,000 | Tokens per answer | Recalls | Median seconds |
|---|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| experience | none | luna | 62 | 38 | 39 | 17 | 15 | 15 | 15 | 1813 | 125 | 2.27 |
| experience | none | sol | 66 | 42 | 38 | 20 | 16 | 15 | 15 | 1858 | 138 | 2.47 |
| navigation | none | luna | 86 | 62 | 59 | 23 | 22 | 18 | 23 | 2083 | 147 | 2.54 |
| navigation | none | sol | 108 | 84 | 73 | 28 | 26 | 27 | 27 | 2260 | 158 | 2.58 |
| previous | luna | luna | 83 | 59 | 56 | 23 | 22 | 20 | 18 | 2054 | 101 | 2.93 |
| previous | luna | sol | 91 | 67 | 61 | 25 | 22 | 22 | 22 | 1948 | 89 | 3.29 |
| previous | sol | luna | 118 | 94 | 87 | 28 | 31 | 29 | 30 | 2063 | 86 | 2.92 |
| previous | sol | sol | 133 | 109 | 94 | 34 | 34 | 33 | 32 | 2096 | 82 | 2.71 |
| maintenance | luna | luna | 78 | 54 | 51 | 22 | 20 | 18 | 18 | 1903 | 111 | 3.02 |
| maintenance | luna | sol | 82 | 58 | 53 | 22 | 22 | 19 | 19 | 1776 | 103 | 3.09 |
| maintenance | sol | luna | 83 | 59 | 59 | 21 | 22 | 20 | 20 | 1618 | 86 | 2.74 |
| maintenance | sol | sol | 94 | 70 | 64 | 25 | 25 | 22 | 22 | 1908 | 105 | 2.96 |
| progressive | luna | luna | 76 | 54 | 48 | 17 | 21 | 16 | 22 | 2228 | 122 | 2.95 |
| progressive | luna | sol | 121 | 97 | 85 | 32 | 30 | 29 | 30 | 3113 | 156 | 3.91 |
| progressive | sol | luna | 108 | 84 | 84 | 27 | 27 | 28 | 26 | 1909 | 92 | 3.00 |
| progressive | sol | sol | 128 | 104 | 96 | 32 | 32 | 32 | 32 | 1966 | 81 | 3.04 |

With no worker, the new reader gained 24 Luna answers and 42 Sol answers.
The combined gains were 21, 21 and 24 across the three seeds.
Simulated reports occupied 375 of 480 raw cards per previous reader and 156 of 372 per progressive reader.
This comparison changes ranking, navigation instructions and card limits together.

Previous with Sol Discovery won overall for both readers.
Against that configuration, Progressive gained three matched Luna answers and lost thirteen.
It gained two matched Sol answers and lost seven. Sol tied on two seeds and lost five answers on the third.
The new reader used fewer foreground tokens with Sol Discovery. Median latency increased for both readers.

## Discovery

The saved count uses database versions. The receipt flag is available only in Maintenance and Progressive.
The report counts versions of links across revisions. A link count does not measure unique relationships.

| Policy | Worker | Tokens | Saved / attempted | Revisions | Evidence unavailable | Document conflicts | Supporting links | Supersessions |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| previous | luna | 120342 | 22/28 | 0 | 2 | 0 | 0 | 3 |
| previous | sol | 237470 | 69/100 | 17 | 25 | 5 | 1 | 4 |
| maintenance | luna | 112843 | 12/14 | 1 | 0 | 0 | 0 | 0 |
| maintenance | sol | 288628 | 18/50 | 4 | 29 | 1 | 0 | 1 |
| progressive | luna | 105294 | 15/16 | 0 | 0 | 0 | 0 | 0 |
| progressive | sol | 204778 | 54/66 | 18 | 2 | 7 | 0 | 9 |

The progressive workers reported 69 successful writes. The database contained 69 versions.
Sol reduced unavailable evidence errors from 29 to two versus Maintenance.
The two remaining attempts mixed current addresses with earlier event IDs.
The policy still requires delivery before citing earlier evidence.

## Navigation diagnostics

Each question appears twelve times per reader and worker. Raw hits count original exchanges returned in Recall experience results.
They exclude the index, document text and other evidence channels.
The history probe targets train-0. The port and build probes target train-3.
The rationale probe targets train-31. It tests the failing Aspen test behind the inherited Pine decision.

| Progressive worker | Reader | Initial pool /12 | Probe port /12 | Probe build /12 | Rationale /12 | Starter calls | Follow calls |
|---|---|---:|---:|---:|---:|---:|---:|
| luna | luna | 0 | 5 | 0 | 11 | 28 | 0 |
| luna | sol | 1 | 11 | 1 | 12 | 8 | 2 |
| sol | luna | 0 | 1 | 12 | 11 | 45 | 0 |
| sol | sol | 0 | 8 | 12 | 12 | 15 | 3 |

Sol with Sol Discovery scored 96/96 on the original questions.
It missed all twelve historical pool questions. Eight included a Recall call. None returned the original exchange as raw evidence.
All twelve port questions returned the original exchange. Sol answered eight correctly.
These failures require separate investigation of historical ranking and tool evidence presentation.

Follow counts match addresses from prior links, children or event references.
They omit semantic navigation through keyword queries. Matching an address does not establish intent.
The four progressive pairs made only five such calls across 451 Recall calls.
No progressive worker stored a supporting link. This experiment provides little evidence for hierarchical navigation.

## Recommendation

Keep Previous with Sol Discovery as the reference. Keep Progressive experimental.
Test temporal queries against current, previous and original values. Vary the location of evidence in the archive.
Replay identical learned snapshots across both readers and compare equal card budgets.
Test retrieval of the exact tool result separately from selection of the correct field.
Add independent histories and repeated Discovery while the archive grows before changing the default.
