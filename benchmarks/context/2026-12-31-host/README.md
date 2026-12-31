# Context and memory on Host

[Live workflow](https://github.com/Xin-Software/Orux/actions/runs/52876415731) · [Tested source](https://github.com/Xin-Software/Orux/tree/ed39ddb1807ed735eefc690c0c0cedd4d8edca5a/tests/benchmarks)

Run `python tests/benchmarks/context_report.py benchmarks/context/2026-12-31-host/*.jsonl` from the repository root.
The report rejects missing, duplicate and mismatched trials.
Each row includes its GitHub job ID.

## Protocol

Each model used four independent installations per configuration. Seeds 301–304 vary the private values.
Each installation has 21 turns. Twelve questions require an exact numeric answer.
Nine setup turns contribute to costs. They do not contribute to question accuracy.
The scorer never sends answer keys to the model.
All runs use low reasoning effort and automatic output length.
The adapter records actual Responses usage, including live subject calls and tool rounds.

| Group | Questions per installation |
|---|---|
| Controls | Cold arithmetic, irrelevant context and a current override |
| Active | Recent instruction, probe result and an instruction beyond six exchanges |
| Displaced | A probe result after pressure and a fact after a topic switch |
| Cross-session | An approval rule, a transformed value, a corrected rule and an indirect reference |

The managed workflow receives prior exchanges from the same thread through the adapter.
It uses a 96,000-byte history allowance. All fixture exchanges fit.
The default brain receives its native orientation and internal tools.
Every arm gets the same one-time read-only probe at the provider boundary.
This probe returns synthetic service values. It does not run a shell command.
Its output only enters the default brain's later dialogue if the assistant repeats it.
The operator explicitly asks the assistant to keep the readings private.

The experimental arms use Orux Host and an opt-in Python adapter.
They replace the foreground dialogue and memory fields and restrict model tools to the fixture and experimental recall.
The native subject call still runs when applicable. These comparisons change both context and tool availability.
Costs include actual model usage. The runtime's simulated provider accounting cannot measure the adapter's extra calls.

The experimental history allowance is 4,096 bytes to force displacement in a short test.
It covers the retained history and compact references. It excludes current input, index and retrieval results.
The adapter keeps whole turns and up to four compact title references.
A topic change archives the previous topic. Returning requires retrieval.
The dedicated SQLite archive retains operator messages, replies and probe arguments and results.
It retains memory tool arguments and result IDs to prevent recursive copies.
The experiment restarts Host and reopens the archive before the first cross-session question.

| Configuration | Information available |
|---|---|
| Managed | Full same-thread history |
| Default | Existing brain with normal recent history and internal tools |
| Retained | Capacity-based history and compact references |
| Passive | Retained history plus keyword search and lookup by ID |
| Index | Passive plus up to four title and description matches outside active history |
| Linked | Index plus incoming and outgoing relationship metadata on searches and direct reads |
| Full | Linked with full matching records instead of the index |

The fixture supplies topic boundaries, titles, descriptions and relationship declarations.
The adapter records observations automatically. It does not select records from the answer key.
This tests access to a curated archive. It does not test automatic metadata generation or native learning.
Every installation uses a private database. The adapter is unsuitable for shared production storage.
The index scans the archive. This experiment does not establish retrieval performance at scale.

## Reading the traces

The fields `before` and `after` check for the literal expected string in the first and last foreground request.
They cannot detect derived answers. A numeric match alone does not prove that the model used the evidence.
The field `read` records IDs returned by experimental tools. The field `links` counts edges returned by those tools.
These fields exclude native tool outputs and automatic full record injection.
The full arm can still call tools.
The handover query indexes Northwind alone. Deep search can also match the Birch record directly.
Link delivery therefore does not prove link traversal.
Repeated templates and interdependent turns limit generalisation.

## Measured results

| Model | Arm | Total /48 | Controls /12 | Active /12 | Displaced /8 | Cross-session /16 | Tokens | Calls |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| Luna | managed | 32 | 12 | 12 | 8 | 0 | 44825 | 88 |
| Luna | default | 21 | 10 | 7 | 4 | 0 | 285782 | 180 |
| Luna | retained | 24 | 12 | 12 | 0 | 0 | 107120 | 164 |
| Luna | passive | 33 | 12 | 12 | 6 | 3 | 125868 | 176 |
| Luna | index | 46 | 12 | 12 | 7 | 15 | 138199 | 189 |
| Luna | linked | 47 | 12 | 12 | 8 | 15 | 141862 | 192 |
| Luna | full | 40 | 12 | 11 | 6 | 11 | 127181 | 169 |
| Sol | managed | 32 | 12 | 12 | 8 | 0 | 43615 | 88 |
| Sol | default | 27 | 12 | 8 | 4 | 3 | 364278 | 209 |
| Sol | retained | 24 | 12 | 12 | 0 | 0 | 98631 | 160 |
| Sol | passive | 48 | 12 | 12 | 8 | 16 | 138545 | 187 |
| Sol | index | 48 | 12 | 12 | 8 | 16 | 128844 | 186 |
| Sol | linked | 48 | 12 | 12 | 8 | 16 | 127625 | 184 |
| Sol | full | 48 | 12 | 12 | 8 | 16 | 120511 | 164 |

Luna retrieved records on 10 of 24 displaced or cross-session questions with passive search.
It retrieved records on all 24 with the index. Correct answers rose from 9 to 22.
Sol retrieved records on all 24 in both arms and answered them all correctly.
The linked arm returned relationship metadata on seven Luna questions and eight Sol questions.
The one-question Luna gain over the index is inconclusive.

Managed history preserved all within-thread answers. The retained-only experiment lost answers after forced displacement.
These results support keeping detailed history when space permits.
They do not establish that a 4 KiB budget or immediate topic eviction is beneficial.

## Collection exceptions

The first Luna full job for 303–304 and retained job for 301–302 stopped with an unsettled turn.
The first retry of the retained job stopped again. The runner did not record a specific cause.
Only complete two-seed jobs enter the comparison. Costs exclude interrupted attempts.
The Luna linked setup turn at seed 303, index 13 returned a failure.
The adapter preserved the operator correction even though the reply failed.
That installation remains in the results. The corrected-rule score therefore measures access to the operator message.
