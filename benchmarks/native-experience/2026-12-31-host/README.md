# Native experience on Host

On 31 December 2026 we ran [20 live jobs](https://github.com/Xin-Software/Orux/actions/runs/52946445425)
at [a68f90ca](https://github.com/Xin-Software/Orux/commit/a68f90ca04151ff409dcec56d1d5f631e0e3b012).
Keep the default unchanged. Use 16 KiB as the next experimental reference.

## Method

Each model and configuration ran four independent installations with seeds 301 to 304.
Each installation handled 24 turns, including 10 setup turns and 14 exact-answer checks.
All 960 turns completed. All 40 trials used the one-time probe.
Usage covers setup and scored turns, including auxiliary calls. P95 is per turn in seconds.
The jobs used low reasoning effort. Parallel runner timings are descriptive.

Managed kept ordinary thread history. Extract used the stage 3.5 Python transcript adapter.
Both used a synthetic probe. Default and both native arms used the Orux Host service,
the same restricted tool set and a real single-use shell fixture. The native relay did
not inject history. Host restarted before the first fresh conversation.
The budgets apply to recent exchanges, excluding cards, instructions and other prompt data.

## Results

| Model | Configuration | Controls /12 | Active /12 | Pressure and switch /8 | Fresh /16 | Rule and recheck /8 | Total /56 | Calls | Tokens | P95 |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| luna | managed | 12 | 12 | 8 | 0 | 0 | 32 | 100 | 46681 | 1.75 |
| luna | default | 9 | 10 | 5 | 1 | 1 | 26 | 226 | 388161 | 4.64 |
| luna | extract | 12 | 12 | 8 | 14 | 8 | 54 | 215 | 188389 | 4.02 |
| luna | Native 4 KiB | 10 | 11 | 8 | 16 | 7 | 52 | 212 | 353872 | 3.24 |
| luna | Native 16 KiB | 12 | 12 | 8 | 15 | 6 | 53 | 208 | 366076 | 3.51 |
| sol | managed | 12 | 12 | 8 | 0 | 0 | 32 | 100 | 45190 | 1.72 |
| sol | default | 12 | 9 | 8 | 4 | 4 | 37 | 243 | 450384 | 5.01 |
| sol | extract | 12 | 12 | 8 | 16 | 8 | 56 | 210 | 175216 | 4.03 |
| sol | Native 4 KiB | 12 | 12 | 8 | 16 | 8 | 56 | 226 | 403167 | 5.02 |
| sol | Native 16 KiB | 12 | 12 | 8 | 16 | 8 | 56 | 215 | 398847 | 4.46 |

Controls check arithmetic, distraction and a job-specific override. Active checks a recent
fact, tool output and delayed recall. Fresh covers reset, transfer, revision and a linked fact.
The 64 checks answerable within the current conversation include the override after reset.

- Managed and 16 KiB both scored 64/64 on current information. Default scored 53/64.
- On prior conversations, managed scored 0/48, default 10/48, 4 KiB 47/48 and 16 KiB 45/48.
- After the log, all eight 4 KiB runs compacted and used Recall. At 16 KiB all eight
  retained the previous 11 exchanges. Both got all eight build numbers right.
- Luna at 4 KiB missed one immediate tool reading, two overrides and one rule.
  At 16 KiB it missed one correction and two rules. Sol passed all native checks.

The native configurations used about twice the tokens of Extract. The tool sets and
prompts differ. This comparison cannot isolate the cost of storage or compaction.
Only four seeds vary the facts in a fixed script. The numbers do not establish a
reliable difference between budgets or general learning. Managed lacks access to
prior threads by design. Test novel tasks and conflicting evidence before promotion.

## Reproduce the summary

From the repository root run the following command.

```sh
python3 tests/benchmarks/native_report.py benchmarks/native-experience/2026-12-31-host/*.jsonl
```

Each row identifies its Actions job. Cost rows account for adapter and managed overhead.
The report checks for missing and duplicate cases. It does not call the models.

## Native implementation and verification

Set `ORUX_EXPERIMENT_EXPERIENCE_BYTES` on the service to opt in.
Leave it unset to keep the existing default. Values below 512 disable the experiment.
The effective limit cannot exceed one third of the smaller request and value limits.
Zero history or recall also disables it.

The reader joins settled dialogue with inbox and local tool records. It does not write a
second transcript. It includes only eligible unrouted local operator exchanges. This lets
the local operator search across conversations. Use isolated databases for unrelated users.
Recent context uses whole exchanges. Displaced ranges expose the first and last cards
and can be opened recursively with Recall. The index offers up to four lexical matches.
The existing knowledge graph remains separate. A range is a navigation aid.
It does not infer semantic links or create knowledge.

The recent page uses the latest 256 eligible exchanges in the thread. Search checks
the latest 256 across threads. Direct identifiers can reach older eligible records.
Oversized records return a summary and source identifiers. There is no full paging of
oversized tool results. Internal workflow calls are not a replayable tool transcript.

After the live run we tightened evidence scope, added source receipts, accounted for
nested recent history under pressure and moved JSON measurement outside the domain.
The [scripted checks](https://github.com/Xin-Software/Orux/actions/runs/52948000859)
passed at [633b15be](https://github.com/Xin-Software/Orux/commit/633b15be18733a1040f9b7a6f26d7aa5ef891379).
They check range expansion, exclusion, explicit routes, source receipts, the tool
result and restart recovery. Live scores refer to the earlier revision above.
