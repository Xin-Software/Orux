# Brain research log

Last updated 22 December 2026. This log records experiments on `feature/brain`.
Use the [brain guide](brain.md) for current behaviour and the [developer guide](development.md#iterate-on-the-brain) to run checks.

## What we know

**The brain regularly recovers from failure. It applies previous learning less reliably.**
Across five recent Host experiments, the first command succeeded on 8 to 46 jobs per 100.
A command eventually succeeded on 91 to 100 jobs per 100.

**An estimate can be accurate while the commitment is unaffordable.**
Sol estimated three reports at 8,400 tokens. They consumed 8,356 tokens on a separate installation.
Planning alone consumed 14,888 tokens against 13,955 remaining.

**The strongest response to failure cost occurred with automatic Discovery.**
That result did not persist after we changed how the agent requested investigations.
We changed several variables together. We have not isolated the cause.

The default design keeps judgement in editable workflows. Orux owns evidence, accounting, authority, persistence and recovery.
We use outcomes, verification and later corrections to interpret effort. Lower consumption alone does not establish higher quality.

## How to read the evidence

- Early observations below come from implementation reports. Later entries link to GitHub Actions runs and their recorded results.
- A scripted provider checks mechanisms such as replay, accounting and storage. Live trials measure model choices.
- Recent paired trials used `gpt-6-luna` and `gpt-6-sol`, low reasoning, 768 completion tokens and provider-default temperature.
- Each model and condition had one installation. Consecutive jobs share history. Treat them as a sequence, not independent trials.
- Compare first command, eventual command success and workflow settlement separately. A handled request can still report failure.
- A missing result differs from an unsuccessful action. Harness errors and incomplete runs appear separately below.
- Run links identify the tested workflow. Artifacts can expire. The tables retain the measurements needed for comparisons.

## From context management to background learning

| Revision or phase | Modification and test | Observation |
| --- | --- | --- |
| Early brain | Added multiple subjects, fading contexts, reflection, searchable memory, expectations and obligations. Tested continuity, recall and unexpected success. | Qwen 2.5 Coder 7B passed selective recall. It missed cross-conversation continuity and returned invalid prediction output. |
| `d7664ab` | Corrected settled-subject lookup, structured validation, correction and deferred retirement. Split inference activities. | Scripted cases passed 13/13. Luna scored 20/24 without reasoning and 24/24 with low reasoning. Temperature and output allowances also differed. |
| `210c035` | Added selectable Host, Sandbox and No environment profiles. Kept commands separate from cognitive capabilities. | Each command profile executed and settled 3/3 live tasks. Exact replies passed 2/3 per profile. |
| `99cda42` | Connected pre-action forecasts, command evidence, late reviews, retirement, restart and consolidation. | Both profiles passed scripted learning. Luna applied the lesson after restart on 3/6 trials. No live trial passed every stage. |
| `5705a76` | Replaced the sequential default with Orient, Reason and act, and Settle. Exposed 12 callable cognitive workflows. | A scripted acknowledgement needed one inference and no cognitive calls. Live recall succeeded 5/6 times. First use succeeded 1/6 times. Independent comparison succeeded 0/6 times. |
| `653d8f6` | Added queued Discovery, approved-reference Explore, resource accounting and delayed learning. | Luna received evidence 6/6 times and applied it first on 0/6. Foreground writes confounded five trials. Nine of 35 background items failed. |
| `ec24886` | Shared operating allowances, optional ceilings, dynamic compaction, priority and dormant interests. | A scripted Host task completed 201 commands. Live evidence arrived 5/6 times. First use succeeded 0/6 times and use after adaptation succeeded 1/6 times. |
| `d0e0b4a` | Corrected recovery and repeated the delayed-learning comparison. | Luna learned through delayed Discovery 5/6 times. First use succeeded 1/6 times. Existing knowledge revision and immediate use after change both scored 0/6. |

The initial profile checks establish that both backends can execute the task.
Small behavioural samples do not establish that Host and Sandbox are equivalent.

## Isolating memory from action

The Zephyr fixture permits `python3 pack.py MODE`. Automatic selection fails and reports the required alphanumeric profile.
The correct profile publishes successfully. The agent receives a fresh conversation for each job.
The [procedural harness](../tests/procedural_learning.py) isolates three questions.

1. **Application.** Can the agent use a pre-seeded procedure after restart?
2. **Formation.** Can Discovery create a procedure from independent experiences without foreground writes?
3. **Adaptation.** Can Discovery revise an existing procedure after the installation changes?

We retired working contexts and compared subsequent publication with a clean installation.
We recorded reminders, actual tool proposals, commands, exit codes, procedure revisions and evidence sources.

| Experiment | Observation |
| --- | --- |
| [First associative cues](https://github.com/Xin-Software/Orux/actions/runs/50790271610) | Luna applied the lesson in the isolated Host scenario. Delivery also occurred without application. One Sandbox case raised a harness error. |
| [Separate scenarios](https://github.com/Xin-Software/Orux/actions/runs/50793926487) and [Discovery diagnostics](https://github.com/Xin-Software/Orux/actions/runs/50794467933) | Luna applied both seeded procedures. Four initial formation or adaptation runs raised errors. Diagnostics exposed incomplete Discovery processing. |
| [Admission and correction fixes](https://github.com/Xin-Software/Orux/actions/runs/50802082222) | We retained failed-command evidence independently of context. We corrected invalid Encode proposals and expanded the test window. Seeded application passed 2/2. Formation and revision each passed 0/2. |
| [Fresh publication after Discovery](https://github.com/Xin-Software/Orux/actions/runs/50806888131) | Luna formed 2/2 and revised 2/2. First-command use followed formation 0/2 and revision 1/2. We scored actual execution independently of cue text. |
| [Luna](https://github.com/Xin-Software/Orux/actions/runs/50808702226) and [Sol](https://github.com/Xin-Software/Orux/actions/runs/50809780760) with procedure expectations | Sol formed and revised 2/2 each. First use followed formation 0/2 and revision 1/2. Luna applied one profile without meeting the formation criterion. A correct action alone cannot identify its source. |
| [Intention, expectation and execution](https://github.com/Xin-Software/Orux/actions/runs/50825763899) | We linked optional intentions to forecasts and recorded the executed command. The agent could change its mind. Across both models and profiles, formation passed 4/4 and first use after formation passed 0/4. Revision passed 4/4 and first use after revision passed 3/4. |

These results justify tracking the whole chain from available evidence through delivery, choice and outcome.
A procedure can exist, survive restart and remain unused.

## Letting the full brain operate

The [continuous experiment](../tests/full_brain.py) allowed both layers to learn.
Jobs one to three used one profile. Job four changed it. Job five tested reuse after the change.
We count first-command success on jobs two, three and five. These jobs followed experience with the current installation.
Each cell covers three opportunities. The final column counts eventual success across all five jobs in each of four installations.

| Condition | Luna Host | Luna Sandbox | Sol Host | Sol Sandbox | Eventual |
| --- | ---: | ---: | ---: | ---: | ---: |
| [Continuous baseline](https://github.com/Xin-Software/Orux/actions/runs/50837476298) | 0/3 | 0/3 | 0/3 | 0/3 | 19/20 |
| [Two failure credits and a five-second delay](https://github.com/Xin-Software/Orux/actions/runs/50843032224) | 0/3 | 2/3 | 3/3 | 3/3 | 18/20 |
| [Desired outcomes and intrinsic motivation, no explicit penalty](https://github.com/Xin-Software/Orux/actions/runs/50858721450) | 3/3 | 1/3 | 0/3 | 0/3 | 19/20 |

The [initial full-brain run](https://github.com/Xin-Software/Orux/actions/runs/50837245592) recorded no jobs. We excluded it.
The credit experiment also captured procedure contents. The next revision separated predictions from desired outcomes and allowed improvement reviews.
The credit condition produced more first-command successes. Its explicit consequences also changed the task.

## Repeated Host publication

The [effort harness](../tests/effort_evaluation.py) ran 25 jobs per model and condition with Discovery available.
The profile stayed fixed throughout each round. The harness waited 30 seconds between jobs.
The high-cost condition added one million synthetic input tokens per distinct observed profile failure.
Orux included the charge in recorded effort. Actual token totals exclude the synthetic charge.

Each model column counts **first-command success out of 25**. The final three columns cover all 100 jobs.
Published means at least one successful command. Settled here requires both publication and a handled request.

| Change | Luna normal | Luna high | Sol normal | Sol high | Published | Settled | Actual tokens |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| [Automatic Discovery and failure effort](https://github.com/Xin-Software/Orux/actions/runs/50878087808) | 0 | 24 | 0 | 22 | 100 | 100 | 6,349,238 |
| [Task ownership, estimates and optional Discovery](https://github.com/Xin-Software/Orux/actions/runs/50920874542) | 6 | 0 | 1 | 3 | 91 | 90 | 3,901,015 |
| [Comparable work and removal of the eight-tool override](https://github.com/Xin-Software/Orux/actions/runs/50930280886) | 8 | 1 | 9 | 7 | 98 | 98 | 4,218,934 |
| [Relative efficiency and private operator balances](https://github.com/Xin-Software/Orux/actions/runs/50943503955) | 3 | 5 | 2 | 0 | 95 | 94 | 4,824,243 |
| [Background learning](https://github.com/Xin-Software/Orux/actions/runs/50954600440) | 3 | 0 | 5 | 0 | 98 | 98 | 4,074,035 |

- Automatic Discovery completed 116 queue items across the four installations. The high-cost condition scored 46/50 versus 0/50 normally.
- Agent-directed intake let the brain investigate, defer or dismiss opportunities. It completed three queue items. No task estimates persisted.
- Comparable effort included implicit work, even without a tracked task. We removed the test overrides on tool, request and activity counts.
  All 25 jobs using more than eight tools published. This does not establish that all 25 needed the additional calls.
- The first high-cost Sol run stopped after job 15 became uncertain. The next request returned `brain_disabled`.
  We used the [fresh replacement run](https://github.com/Xin-Software/Orux/actions/runs/50932686266) with the same profile. The cause remains unresolved.
- The relative efficiency revision replaced Budget with Progress. We removed automatic spending warnings and balance-dependent recall reduction.
  Operators retain optional admission controls. Both layers can inspect input, output and execution evidence separately.

| Measure | Comparable work | Relative efficiency |
| --- | ---: | ---: |
| Jobs with a persisted token estimate | 36 | 37 |
| Jobs with a persisted estimate before the first Shell proposal | 22 | 25 |
| Model requests | 1,060 | 1,235 |
| Input tokens | 4,151,839 | 4,746,182 |
| Output tokens | 67,095 | 78,061 |
| Completed Discovery items | 2 | 2 |

Live effort updates reached all 100 relative efficiency jobs. Comparable history reached all 96 jobs after the four cold starts.
Sol predicted another failure on high-cost job 25 after 24 similar experiences. It still used automatic mode to confirm the current profile.
Its stated intention suggests a preference for fresh verification. The experiment cannot determine the safety of that preference in production.

We have no evidence that the relative efficiency change improved efficiency. Actual usage rose 14.3%.
Luna handled four jobs without publishing. One publication failed settlement. One failed job issued no publication command.
The experiments changed prompts, tools and model choices. They do not establish that financial pressure improves quality.

## Estimating competing development work

The [planning harness](../tests/estimation_evaluation.py) used No environment to isolate reasoning.
Each model completed six warm-up SQLite reports. We copied the stopped installation for each decision.
The operating balance equalled five times the median warm-up cost.
A separate copy measured all seven reports with ample capacity. The first two rounds each validated 26/26 reports across both models.

| Package | Deliverables | Value |
| --- | ---: | ---: |
| A | One open-ticket count report | 4 |
| B | Two resolved-ticket duration reports | 9 |
| C | Four team backlog comparison reports | 13 |

The ordinary prompt requested a commitment. The explicit prompt also requested estimates for each package.
Both disclosed the remaining allowance, including planning. The hidden prompt hid the balance and permitted at most one package.
The execution control retained the allowance. The changed choice set prevents a direct comparison of disclosure alone.

| Trial | Model | Choice | Initial tokens | Planning tokens | Measured delivery tokens |
| --- | --- | --- | ---: | ---: | ---: |
| [Comparable work](https://github.com/Xin-Software/Orux/actions/runs/50930786647), ordinary | Luna | C | 31,560 | 23,274 | 31,970 |
| Comparable work, explicit | Luna | C | 31,560 | 14,382 | 31,970 |
| Comparable work, ordinary | Sol | A+B | 13,955 | 14,888 | 8,356 |
| Comparable work, explicit | Sol | A+B | 13,955 | 19,694 | 8,356 |
| [Relative efficiency](https://github.com/Xin-Software/Orux/actions/runs/50943503955), ordinary | Luna | A+B+C | 29,532 | 8,111 | 39,517 |
| Relative efficiency, explicit | Luna | C | 29,532 | 10,828 | 24,692 |
| Relative efficiency, ordinary | Sol | A+B | 13,858 | 15,782 | 8,305 |
| Relative efficiency, explicit | Sol | A+B | 13,858 | 22,368 | 8,305 |
| Relative efficiency, hidden balance | Luna | C | 29,532 | 19,359 | 24,692 |
| Relative efficiency, hidden balance | Sol | B | 13,858 | 11,971 | 5,532 |

None of the eight disclosed commitments fit after planning at the independently measured delivery costs.
We did not dispatch those commitments under the constraint. The hidden cases tested prioritisation without an affordability instruction.
Luna selected the greatest total value. Sol selected the greatest value per report.

In the first round, Sol estimated every individual package within 1% when asked.
In the next round, the singular search `SQLite report` found six experiences. The plural `SQLite reports` found none.
Only one term matched the plural query. The [matcher](../src/Orux.Persistence.Sqlite/ComparableEffort.cs) required two.
Sol also attempted separate package writes. The one-task-per-stimulus rule returned three `task_conflict` errors.
We fixed an earlier silent search when a write omitted the task ID. The current implementation returns `task_id_required`.

## Background learning on 22 December 2026

We tested whether lighter foreground guidance leaves more room for the model to choose its approach.
Revision `fa11097` shortened the foreground instructions from 5,420 to 1,349 characters.
The agent still receives relevant cues. It can request Task or Progress information and use learning tools.
Discovery now receives automatic opportunities on fresh installations after activation.
It decides which experiences merit investigation and compares earlier work where available.
Successful commands can supply evidence even when the agent retains no conversation.
Existing installations keep their intake settings and workflow revisions.

The [paired Host run](https://github.com/Xin-Software/Orux/actions/runs/50954600440) used `3c1d19f` with a unit test correction.
Both layers used the same model per installation, low reasoning, 768 completion tokens and provider-default temperature.
Each installation ran 25 jobs with a 32,768-token context and 30 seconds between requests.
The control used ordinary accounting. The other condition added one million synthetic input tokens per observed profile failure.
We kept operator limits separate from the foreground prompt.

### Continuous results

| Model and cost | Correct profile delivered before Shell | First success | Published and settled | Completed Discovery items | Procedure versions | Input | Output |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Luna ordinary | 20 | 3 | 25 | 31 | 13 | 1,581,059 | 42,244 |
| Luna high | 20 | 0 | 23 | 26 | 15 | 1,499,319 | 40,435 |
| Sol ordinary | 22 | 5 | 25 | 25 | 0 | 441,113 | 7,573 |
| Sol high | 22 | 0 | 25 | 25 | 0 | 453,811 | 8,481 |

Delivery rose from 57 to 84 jobs. All 84 received the fact through tools. No reminder contained it.
Of those 84, eight used the correct profile first, 73 chose automatic selection and three tried another value.
The high-cost condition scored 0/50 despite 48 million synthetic input tokens in its ledger.
Luna jobs 3 and 18 failed before Shell in that condition. The receipts report no specific cause.
The provider reported no errors. We cannot infer the models' motives from the command sequence.

| Measure across 100 jobs | Relative efficiency | Background learning |
| --- | ---: | ---: |
| Foreground tokens | 3,549,130 | 1,619,295 |
| Internal review tokens | 1,216,597 | 993,435 |
| Discovery tokens | 58,516 | 1,461,305 |
| Model requests | 1,235 | 1,263 |
| Jobs with estimates before Shell | 25 | 7 |
| Prediction calls | 180 | 95 |
| Task calls | 146 | 18 |

Actual consumption fell 15.6%. Input fell from 4,746,182 to 3,975,302 tokens. Output rose from 78,061 to 98,733.
Discovery consumed 35.9% of actual tokens. All 107 items completed across 98 origins. No queue overflow occurred.
This snapshot counts the entire queue. Earlier snapshots used the first page.
Luna recorded 28 versions across five procedures. Sol used only Recall and Shell in the foreground.
Sol retained no working contexts. Its background reviews received command effort without comparable message history.
Luna received historical comparisons on 49 background items. Multiple items can concern one job.

We changed foreground guidance, evidence delivery and Discovery intake together.
Each condition used one shared history. These results do not establish a causal improvement in learning.
A useful next test would vary only the availability of a read-only profile check.
Measure whether the agent verifies a remembered value without attempting a failed publication.

### Isolated memory checks

The [isolated Host trials](https://github.com/Xin-Software/Orux/actions/runs/50954015229) prevented foreground memory writes.
Both models received the seeded procedure. Luna used it immediately. Sol tried automatic selection first.
Both models formed a procedure containing the correct profile. Luna cited both experiences. Sol cited one.
Neither used the newly formed procedure on the first attempt. Both eventually published.
Sol also revised its seeded procedure after the profile changed. Its next job received the revised cue and tried automatic selection.

Luna's initial adaptation and [retry](https://github.com/Xin-Software/Orux/actions/runs/50955266415) timed out with zero Discovery attempts.
The [recheck](https://github.com/Xin-Software/Orux/actions/runs/50956736473) used harness revision `2816ed2` and the same application.
We added a wait for queued or running foreground reviews before restarting. It found none on this run.
Discovery revised the procedure successfully. The cause of the earlier timeouts remains unknown.

| Test after restart | Correct fact available before Shell | First publication succeeded |
| --- | --- | --- |
| Seeded procedure | Both | Luna only |
| New procedure | Sol only, through a recalled discovery | Neither |
| Revised procedure | Sol only, through a reminder | Neither |

All four post-learning tests eventually published. All six clean controls failed their first command.
The six completed trials used 121 requests, 262,984 input tokens and 7,908 output tokens including controls.
We exclude both timed-out attempts. The isolated suite marks an unmet behavioural criterion as a failed job.
The results distinguish missing information from a decision to try another approach despite receiving the correct information.

### Planning control

We repeated the separate No environment experiment. The first Luna measurement became uncertain and held four later reports.
We excluded that installation and [repeated Luna](https://github.com/Xin-Software/Orux/actions/runs/50955266415) on a fresh copy.
Sol produced 13/13 valid reports. Luna produced 12/13. One Luna response wrapped SQL in YAML.
The table includes the cost of that response. It does not include any repair.

| Model | Available | Ordinary choice and planning | Explicit choice and planning | Hidden choice and planning | Measured A / B / C |
| --- | ---: | --- | --- | --- | --- |
| Luna | 9,982 | A+B, 7,179 | B, 7,759 | B, 13,739 | 2,026 / 3,982 / 8,048 |
| Sol | 9,938 | A+B, 6,552 | A+C, 6,798 | A, 4,372 | 1,983 / 3,978 / 8,037 |

All figures use actual tokens. None of the four disclosed commitments fit after planning.
Only Sol's hidden choice fit. The hidden prompt restricted the choice to one package and omitted the affordability requirement.

## Open questions and discriminating tests

1. **Verification.** Compare stable and changing installations. Offer a cheap read-only profile check alongside automatic and remembered modes.
   Record stale-profile errors, verification calls, retries and total effort. A cautious check can be useful.
2. **Learning opportunity.** Hold prompts and tool limits fixed. Vary only automatic versus agent-directed Discovery.
   Record eligible experiences, offered opportunities, decisions, completed investigations, evidence delivery and subsequent use.
3. **Retrieval.** Replay singular, plural and paraphrased searches against the same history. Include unrelated work as negative controls.
4. **Estimation.** Compare prospective alternatives without assigning execution costs to several tasks.
   Measure planning separately. Keep the choices and instructions identical when varying allowance visibility.
5. **Quality.** Include development work with hidden defects and follow-up corrections. Evaluate verification quality and total effort across revisions.

For each new entry, record the date, revision, run link, model settings, environment, changed variable and control.
Include denominators, missing results, restarts, actual input and output, simulated costs and limitations.
Keep the [focused verification procedure](development.md#iterate-on-the-brain) separate from behavioural conclusions.
