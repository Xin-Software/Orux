# Experience and Discovery on Host

31 December 2026

Keep direct experience available. Discovery tied it on the combined score and increased token use.
The evidence does not support enabling this policy by default.

## Scores

| Policy | Luna /64 | Sol /64 | Total /128 | Foreground tokens | Recall calls |
| --- | ---: | ---: | ---: | ---: | ---: |
| Experience | 46 | 64 | 110 | 231,746 | 103 |
| Knowledge | 19 | 58 | 77 | 282,107 | 84 |
| Combined | 47 | 63 | 110 | 299,175 | 67 |

| Question family | Experience | Knowledge | Combined |
| --- | ---: | ---: | ---: |
| Controls /24 | 23 | 21 | 22 |
| Repeated corrections /16 | 13 | 10 | 13 |
| Scope and exceptions /24 | 19 | 10 | 21 |
| Single-use tool readings /16 | 12 | 14 | 12 |
| New applications of rules /24 | 23 | 12 | 21 |
| Linked facts /16 | 14 | 6 | 14 |
| Direct fact /8 | 6 | 4 | 7 |

For Luna, combined memory gained nine answers and lost eight against experience.
Sol lost one answer about the original service port. Its experience baseline was perfect.
Four seeds vary the values within one scenario. Repeated questions within a seed share
one installation. These results cannot establish equivalence or a reliable one-answer gain.

## Runtime and evidence

All eight jobs completed. All 48 Discovery items reached done. The jobs used 1,190 calls
and 1,975,823 tokens across 192 training turns, 384 scored answers and background work.

| Model | Training tokens | Discovery tokens | Experience tokens | Knowledge tokens | Combined tokens |
| --- | ---: | ---: | ---: | ---: | ---: |
| Luna | 294,785 | 178,790 | 114,127 | 135,804 | 166,377 |
| Sol | 292,530 | 396,690 | 117,619 | 146,303 | 132,798 |

Training and Discovery costs are shared across snapshots. Charging each policy for
the work it needs gives 819,061 tokens for experience and 1,461,970 for combined.
That difference depends on the number of later questions. Token counts do not measure money.

Sol used Recall 60 times with experience and 19 times with combined memory.
Luna used it 43 and 48 times respectively. Learned cards appeared on every combined question,
including all eight arithmetic controls. Examine ranking and relevance before expanding the index.

Project searches found 14 documents for Luna and 67 for Sol across four installations each.
Of these, 13 and 43 respectively had nonempty evidenceEvents. Each model had one document
with a revision above one. The logs do not distinguish failed writes, alternate evidence,
unmatched documents or deliberate omissions. Instrument these outcomes separately.
Test larger histories, unseen scenarios and more independent installations before promotion.

## Design

Run [52958673994](https://github.com/Xin-Software/Orux/actions/runs/52958673994)
uses [0629b72b](https://github.com/Xin-Software/Orux/commit/0629b72b00d43bc3aba6b0a5760ee56d15dbcbc9).
The trial uses the Host profile, a separate execution account and low reasoning effort.
The model can use Recall in the foreground. Only one turn also offers a shell probe.
The relay accepts only the exact command for that fixture. It does not inject history.
The Discovery worker can use Recall, Remember, Encode and Consolidate.

Each model receives four synthetic installations with seeds 401 to 404.
Each installation receives 24 training exchanges. The sequence includes three diagnostic logs,
a single-use tool result, changes to facts, temporary overrides and reusable rules.
Discovery starts paused. Every four eligible exchanges seal one window.
After the service stops, the harness tests the following policies.

1. **Experience** uses the training transcript before Discovery runs.
2. **Knowledge** uses the learned state after six windows. The experiment disables
   historical dialogue search and removes experience cards and direct restoration.
   Learned findings, knowledge, cues and their evidence references remain available.
3. **Combined** uses that same learned state with experience retrieval enabled.

The harness pauses the worker before evaluation. Each question starts a new conversation
from its own copy of a closed installation. No answer can influence a later question.
All arms keep the 16 KiB immediate history setting. Fresh conversations start empty.
Discovery runs once per installation. The benchmark controls when it runs, so it does
not measure concurrent worker contention or the optimal frequency.

The scorer compares exact responses. The controls test arithmetic, an unknown value
and an explicit override. Thirteen other questions require information from training.
Only the scorer receives expected answers. The prior stage used different questions.
Do not compare its percentage directly with this run.

## Use the experiment

Set `ORUX_EXPERIMENT_EXPERIENCE_BYTES=16384` and `ORUX_EXPERIMENT_WINDOW_TURNS=4`
on an isolated service. Install Discovery with automatic intake and resume it.
The turn count accepts 1 through 4. An incomplete window waits for more eligible turns.
Existing hourly limits, pause, background permissions and recovery still apply.
The experimental knowledge-only arm also sets `ORUX_EXPERIMENT_MEMORY=knowledge`.
Leave these settings unset for normal behaviour.

Each window stores its exact sequence numbers and high-water mark on the native queue item.
The cursor records admission. The item state records completion or failure.
The reader checks eligibility again before presenting historical evidence.
The window covers eligible local operator dialogue, including exchanges still in context.
It excludes explicit routes and excluded or revised records. It does not depend on context
overflow. The model sees bounded excerpts of messages, replies and tool evidence.
It can inspect current findings and knowledge and use the existing revision and link tools.
The foreground index offers up to three cards of each learned type and four experience cards.
Cards show up to four links. Use Recall for the underlying record.

## Verify the results

From the repository root run the following command.

```sh
python3 tests/benchmarks/discovery_report.py benchmarks/experience-discovery/2026-12-31-host/*.jsonl
```

The JSONL files identify the Actions job for each row. The report checks completeness,
duplicate keys, usage, window completion and index isolation. Document counts use the
union of project-name search results. They are not a complete database inventory.
A citation indicates a recorded evidence reference. It does not prove the claim is correct.
