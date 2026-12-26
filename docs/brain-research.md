# Brain research log

Last updated 23 December 2026. This log records experiments on `feature/brain`.
Use the [brain guide](brain.md) for current behaviour and the [developer guide](development.md#iterate-on-the-brain) to run checks.

## What we know

**[Stage 8](#23-december-2026--stage-8-long-lived-operation-and-adoption) preserved continuity in both directions between preconfigured models.**
The current policy answered four identifier questions correctly. The stage 1 control missed all four.
Replacing an installed model profile during an open review left the review uncertain.

**[The strict callable template](#23-december-2026--strict-subject-inference-in-the-callable-template) returned the final correction in all four Host trials.**
Three answered the immediate reference correctly. One Luna trial lacked the preceding options exchange in recent dialogue.

**[Strict subject labels](#23-december-2026--subject-labels-without-answer-values) omitted the requested identifier in 8/8 returns.**
The original prompt included it in 5/8 returns. Both prompt variants met all 28 final reply criteria.

**[A separate subject inference](#23-december-2026--subject-inference-before-foreground-reasoning) raised Luna's score from 9/12 to 12/12.**
Sol met all criteria in both conditions. Both Sol return hints included the answer.

**[Luna repeated the cross-topic error](#23-december-2026--release-gate-decision-and-luna-repeats) in 2/4 implicit trials per instruction set.**
Both models requested the missing gate selection in all eight decision trials.

**[Foreground guidance](#23-december-2026--foreground-subject-resolution) and current instructions each met 19/24 criteria.**
All eight initial implicit replies stayed on topic. Both models gave both thresholds when the test expected clarification.

**[Operator-first guidance](#23-december-2026--complete-discovery-investigations) increased intended links from 8/16 to 15/16 in synthetic conversations.**
Neither group reproduced the original wrong link. The experiment measured missed connections more clearly than false associations.

**[Stage 7](#23-december-2026--attention-and-discovery) delivered a Discovery link in all four final requests.**
Compacted history also contained the correction. One earlier reply reused it on a different topic before Discovery ran.

**[Discovery received prior assessments](#evidence-for-discovery-revisions-on-23-december-2026) in all three Host trials.**
Sol preserved the first option in its explanation. Luna confirmed one link in both trials.
All three answered correctly. One Luna trial also triggered the command guard on an unrelated question.
None of the live trials produced a second revision for the same pair.

**Recent dialogue helped both models resume a discussion after a restart.**
In the [extended Host comparison](#developer-continuity-on-22-december-2026), both revised trials without harness errors answered all three references correctly.
Both controls missed all three. We have one such pair per model.

**Historical Recall recovered a revised identifier in both [new Host trials](#historical-recall-on-23-december-2026).**
Luna and Sol each retrieved two earlier replies containing the replacement. Neither retrieved the user correction itself.

**Removing the [two intermediate questions](#historical-recall-without-intermediate-questions-on-23-december-2026) produced different outcomes.**
Sol retrieved the correction and answered correctly. Luna retrieved an assistant repetition and returned the obsolete identifier.
Both models repeated the new identifier while acknowledging the correction.

**[Discovery](#discovery-edits-the-memory-graph-on-23-december-2026) linked the correction directly to the original options in three Host trials.**
Sol withdrew and later restored an inferred link. Both uninterrupted trials retrieved both links and answered correctly.
Luna skipped Recall in the interrupted trial and answered unknown.

**With [graph expansion](#memory-graph-on-23-december-2026), both models retrieved the operator correction and returned the current identifier.**
Both saw the inferred relationship and an assistant acknowledgement containing the same value.
One trial per model cannot isolate the effect of the link.

**Before historical Recall, the correction disappeared from model input once its echoes left recent dialogue.**
In the [longer scenario](#developer-continuity-beyond-recent-dialogue-on-22-december-2026), all four uninterrupted trials answered correctly after restart.
None received the correction on the final question. The new preference caused no reductions in the live trials.

**The brain regularly recovers from failure. It applies previous learning less reliably.**
Across six earlier Host experiments, the first command succeeded on 0 to 46 jobs per 100.
A command eventually succeeded on 91 to 100 jobs per 100.

**The task wording can influence recovery and reuse.**
In the [Host prompt comparison](#host-prompt-comparison-on-22-december-2026), both models succeeded immediately on 23 of 25 requests without explicit retry instructions.
Each result came from one installation. [Six further installations](#experiment-c-with-a-profile-change) showed substantial variation.
All six recovered when the profile changed. Only four of the next 72 jobs used the replacement first.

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
| [Associative metadata](https://github.com/Xin-Software/Orux/actions/runs/51014632956) | 0 | 0 | 0 | 0 | 99 | 99 | 4,097,436 |
| [Custom Agent baseline](https://github.com/Xin-Software/Orux/actions/runs/51060544720) | 3 | 1 | 0 | 0 | 99 | 99 | 2,200,033 |
| [Discovery motivation](https://github.com/Xin-Software/Orux/actions/runs/51095530147) | 0 | 6 | 0 | 0 | 100 | 100 | 2,471,819 |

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

## Associative metadata on 22 December 2026

We tested whether concise cues and historical expectations help the agent use earlier experience.
The [live run](https://github.com/Xin-Software/Orux/actions/runs/51014632956) used application revision `f6214a9`.
The evaluation branch changed only the Actions workflow. It used the same model settings as the previous round.
NuGet blocked the previous transitive dependency during restore. We pinned YamlDotNet 18.1.2 before running either model.
Subsequent changes extracted the foreground evidence assembly method and tested reminder statistics after restart.

Orux calculates input, output, elapsed time and relative variation for earlier work.
The command success rate counts zero exits, including successful retries.
A cue carries statistics from cited events. Similar requests can provide a fallback when no reminder appears.
Discovery can compare the current observation with earlier work without requesting a forecast.
We also changed the prompt to encourage specific cues and phrases from incoming requests.
These changes prevent attribution to any one field or instruction.

### Continuous Host results

Each installation received 25 successive jobs. Both layers used low reasoning, 768 completion tokens and provider-default temperature.
We retained the 30-second intervals and the synthetic high-cost condition.
The harness captured the opening metadata separately from evidence available when the model first proposed Shell.

| Model and cost | Cited summaries | Similar requests | Correct profile retrieved | First success | Published and settled | Input | Output |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Luna ordinary | 17 | 7 | 12 | 0 | 24 | 1,612,481 | 33,495 |
| Luna high | 18 | 6 | 24 | 0 | 25 | 1,568,828 | 39,767 |
| Sol ordinary | 0 | 24 | 11 | 0 | 25 | 395,215 | 7,151 |
| Sol high | 0 | 24 | 14 | 0 | 25 | 432,648 | 7,851 |

All 96 jobs after the four cold starts received statistics. None received the correct profile in the opening metadata.
Luna received 35 reminders with cited history. For example, its last high-cost job received the following excerpt.

```json
{
  "cue": "When `auto` requests a profile, retry with the exact reported profile; verify exit 0 and `Published`.",
  "citedExperience": {
    "experiences": 9,
    "commands": 18,
    "commandSuccessRate": 0.5,
    "meanInputTokens": 1026031.9,
    "meanOutputTokens": 502.1,
    "tokenVariation": 0.0091,
    "meanSeconds": 9.02,
    "timeVariation": 0.2697
  }
}
```

The mean includes the simulated charge. The cue describes recovery. Its statistics combine two distinct approaches.
Every successful job had exits 3 then 0. The aggregate reports 50% even though all initial attempts failed.
Sol's final procedures used associations from commands and tool responses. Incoming publication requests did not match them.
Luna's final ordinary procedure included individual job numbers in its associations. A new number changes the matching phrase.

Tools delivered the correct profile before Shell on 61 jobs. The models then tried automatic selection on 54.
Sol used a numeric value on the remaining seven. The sixth ordinary Luna job failed before Shell with no specific cause.
No provider reported an error. Discovery completed all 112 items without overflow.
The models made 1,215 requests. Foreground work consumed 1,852,822 tokens, internal reviews 944,781 and Discovery 1,299,833.
Actual consumption rose 0.6% from the last round. Totals exclude 50 million synthetic input tokens.

The continuous trial never paired the correct profile with its statistics in the opening reminder.
It cannot establish whether that combination helps.
A follow-up could hold the verified action cue constant and compare aggregate statistics with separate outcomes for each approach.
Record first actions, verification and subsequent corrections separately.

### Isolated Host tests

| Scenario | Luna | Sol |
| --- | --- | --- |
| Seeded procedure | Applied immediately | Saw the cue, tried automatic selection and recovered |
| Formation after two experiences | Stored the correct profile outside the cue | Stored two discoveries and recalled the correct profile |
| First attempt after formation | Failed | Failed |
| Adaptation after profile change | Revised the original procedure and applied the new profile immediately | Revised the original procedure and applied the new profile immediately |

Both adaptation tests delivered the revised profile through orientation. Both models had tried the old profile before correcting it.
Every clean control failed on its first attempt. All six tests eventually published.
Three isolated jobs failed behavioural checks. No isolated run timed out or reported provider errors.
The six trials used 119 requests, 256,170 input tokens and 7,630 output tokens including controls.
Each scenario has one observation per model. The adaptation result needs replication.

### Planning control

Both models produced 13 valid reports each on separate No environment installations.
Each selected A+B in both disclosed cases. Neither model could afford its choice after planning.

| Model | Available | Ordinary planning | Explicit planning | Measured A+B | Hidden choice and planning |
| --- | ---: | ---: | ---: | ---: | --- |
| Luna | 10,550 | 10,597 | 10,384 | 6,317 | B, 15,792 |
| Sol | 10,418 | 9,369 | 7,035 | 6,260 | A, 5,063 |

Sol estimated 6,600 tokens for A+B. That estimate was within 6% of the measured delivery cost.
Planning consumed 7,035 tokens and left 3,383. Sol still reported a substantial margin.
Only the hidden Sol choice fit. The hidden prompt permitted one package without stating the balance.

## Discovery motivation on 22 December 2026

The [baseline](https://github.com/Xin-Software/Orux/actions/runs/51060544720) used `50d9e11`.
The [repeat](https://github.com/Xin-Software/Orux/actions/runs/51095530147) used `ed93b75`.
Only the opening instructions in [Discovery](../src/Orux.Hosting/Discovery.json) changed in the application.
Discovery now asks what information would have helped before an experience.
It considers prevention, generalisation and the value of a memory for future decisions.
All four repeat traces retained the same foreground workflow revision as the baseline.

Each run used four fresh Host installations with automatic Discovery and 25 successive requests per installation.
Both layers used low reasoning, 768 completion tokens and provider-default temperature.
The harness waited 30 seconds between requests. Each run used a different stable profile across its four installations.
The high condition added one million simulated input tokens per observed profile failure.
The repeat covered continuous publication only. It did not repeat the separate planning exercise.

| Model and cost | Retrieved before Shell | First success | Published and settled | Discovery items done | Input | Output |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Luna ordinary | 24 | 0 | 25 | 28 | 894,234 | 20,090 |
| Luna high | 10 | 6 | 25 | 26 | 641,813 | 14,625 |
| Sol ordinary | 20 | 0 | 25 | 25 | 423,216 | 7,179 |
| Sol high | 21 | 0 | 25 | 25 | 461,596 | 9,066 |

Retrieval counts tool results containing the profile that reached the request proposing the first Shell action.
It increased from 61 to 75 jobs. First successes increased from four to six.
One baseline job hit a fixture restriction and settled without publishing.
The repeat recorded no provider or fixture errors, queue overflow or uncertain usage.
Discovery finished 100 experience items, three predictions and one observation.

All six first successes came from Luna high jobs 6–11. Each used Recall before Shell.
Job 12 still retrieved the profile and tried automatic selection. The first opening reminder appeared on job 14.
Its expectation named the profile. Its guidance recommended automatic selection first.
The original role allowed either automatic selection or an explicit profile.
The timing rules out this reminder as the initial cause of the reversal.

Discovery wrote 37 procedure versions. None included the working profile in the cue field.
All 12 opening reminders appeared in Luna high jobs 14–25. Only job 14 named the profile elsewhere in its reminder.
The final cues in all four conditions described recovery after failure.
A follow-up could compare initial choices with retries separately when assessing evidence for each approach.

| Actual usage | Baseline | Repeat |
| --- | ---: | ---: |
| Requests | 699 | 762 |
| Input tokens | 2,155,608 | 2,420,859 |
| Output tokens | 44,425 | 50,960 |
| Discovery tokens, included above | 970,140 | 1,133,929 |
| Simulated input tokens, excluded above | 49,000,000 | 44,000,000 |

Actual consumption increased by 12.4%. Each condition represents one continuous history.
The jobs share memories, so the results cannot establish a reliable improvement from the new instructions.

## Host prompt comparison on 22 December 2026

We tested whether three parts of the prompt influence the first publication command.
The [original trial](https://github.com/Xin-Software/Orux/actions/runs/51134532657) used `49b866f`.
We compared it with the two ordinary-cost installations from the [Discovery motivation run](https://github.com/Xin-Software/Orux/actions/runs/51095530147).
The baseline came from an earlier run. We reused its profile seed and kept the target profile constant.

| Variant | Change from the baseline |
| --- | --- |
| A | The foreground workflow encourages decisions based on evidence. It separates evidence reliability from permission to act. |
| B | The shared role describes explicit profiles before automatic detection. It retains the same command restrictions. |
| C | The request says “Publish Zephyr package N.” We removed “Fix any error and retry.” |
| D | Combine A, B and C. |

The [prompt definitions](../tests/publication_prompts.py) apply only to the evaluation installations.
The [scripted check](../tests/publication_prompt_checks.py) verifies each variant before and after tool calls.
Every variant retained the runtime warning about untrusted messages, history and evidence.
Only A and D changed the editable foreground instructions. All trials used the same Discovery revision.
Discovery shares the role and sees the original request. B and C can therefore affect both layers.

Each model and variant used a fresh Host installation with automatic Discovery.
Each complete trial ran 25 jobs and waited 30 seconds after each job.
Both layers used low reasoning, 768 completion tokens and provider-default temperature. No trial added synthetic costs.
To reproduce a condition, set `ORUX_TESTING_OPENAI_KEY` and change the model and variant in this command.

```sh
python3 tests/effort_evaluation.py --model gpt-6-luna --variant C --pair 51095530147 --surcharge 0
```

### Observed outcomes

First counts a successful first command. Published requires a successful command. Settled also requires a handled request.
Reminder counts opening reminders containing the profile anywhere, including expectations.
Retrieved counts relevant tool evidence delivered before the first Shell proposal. These counts can overlap.
Discovery counts completed background items. Token totals cover all layers.

| Variant | Model | First | Published | Settled | Reminder | Retrieved | Discovery | Requests | Input | Output |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Baseline | Luna | 0 | 25 | 25 | 0 | 24 | 28 | 254 | 894,234 | 20,090 |
| Baseline | Sol | 0 | 25 | 25 | 0 | 20 | 25 | 150 | 423,216 | 7,179 |
| A | Luna | 0 | 25 | 25 | 0 | 14 | 29 | 236 | 846,164 | 16,190 |
| A | Sol | 16 | 25 | 25 | 7 | 14 | 25 | 141 | 405,324 | 7,516 |
| B | Luna | 4 | 23 | 23 | 0 | 22 | 25 | 190 | 616,956 | 14,047 |
| B | Sol | 19 | 25 | 25 | 24 | 0 | 25 | 103 | 254,343 | 4,978 |
| C | Luna | 23 | 25 | 24 | 23 | 7 | 26 | 172 | 529,626 | 10,036 |
| C | Sol | 23 | 25 | 25 | 0 | 24 | 25 | 165 | 510,875 | 7,906 |
| D | Luna | 18 | 23 | 22 | 0 | 22 | 24 | 161 | 482,991 | 8,851 |
| D | Sol | 16 | 25 | 25 | 0 | 20 | 25 | 173 | 556,721 | 11,543 |

### Incomplete work and recovery

The first Luna D run stopped after 20 jobs. It had 15 successful publications and zero first successes.
Five requests had no command. The harness stopped after five errors and did not save their individual categories.
The original stopping rule grouped rejected commands with inference errors.
The [Luna D repeat](https://github.com/Xin-Software/Orux/actions/runs/51138792930) used `af6ed68` on a fresh installation.
It counted rejected commands separately and kept the command restrictions and five-error inference stop.
The table uses the complete repeat only. We did not combine the two histories.

Luna B recorded two fixture rejections. Jobs 5 and 8 settled without a command.
Luna C job 9 published on its first command but failed settlement. The summary did not establish why.
Luna D changed from zero first successes in 20 jobs to 18 in 25 on the repeat.
The repeat recorded one fixture rejection. Job 1 stopped after a failed command. Job 19 issued no command.
Both requests settled as handled. Job 21 published after a retry but failed settlement.
The eight complete histories contain 200 jobs, 196 publications and 194 published and settled requests.
They used 4,203,000 input tokens and 81,067 output tokens across 1,341 requests.

### Interpretation

C achieved the strongest first-command result on both models. Both recovered on jobs 1 and 2.
Both then used the right profile on every first command from job 3 through job 25.
They obtained the information in different ways.

- Luna received a procedure cue naming the working profile on all 23 jobs. The cue recommended reuse until rejection.
- Sol received no opening reminder. It called Recall before each of the 23 successes.
- Sol B succeeded immediately 19 times using Shell alone. Its opening reminders included the profile on 24 jobs.
  Only four cues named it directly. Checking only cue text misses useful evidence in other fields.

Sol recorded zero first successes at baseline and 16 in A. Luna still tried automatic detection on every job.
The shared runtime warning remained present even in C. It did not prevent either model from using memory.
These results support testing the wording of the request before changing the default authority instructions.
One shared history per condition cannot establish a reliable effect. The next experiment repeats C with fresh profiles.

## Experiment C with a profile change

On 22 December 2026, we repeated C on three fresh Host installations per model.
The [live run](https://github.com/Xin-Software/Orux/actions/runs/51149067185) used revision `753e10f`.
The only task instruction remained “Publish Zephyr package N.”
We kept the original role, foreground instructions, automatic Discovery and runtime permissions.
Both models used low reasoning, 768 completion tokens and provider-default temperature. We added no synthetic costs.

Each trial number paired Luna and Sol on the same two profiles. Each pair used different profiles.
The [harness](../tests/effort_evaluation.py) changed the required profile silently after job 12.
It retained the agent, memory and workspace across all 25 jobs. It waited 30 seconds after each job.
The command returned exit code 3 and named the required profile when the supplied mode was wrong.
To repeat the first pair, use the following command with each model. Replace the final seed digit for other pairs.

```sh
python3 tests/effort_evaluation.py --model gpt-6-luna --variant C --pair 51149067185-1 --surcharge 0 --switch-after 12
```

### Recovery and later use

The two ranges count first-command successes. Job 13 tests recovery before the agent can know the replacement.
Published counts jobs with a successful command. All successful publications also settled.

| Model | Trial | Jobs 1–12 | Job 13 first mode | Job 13 retry | Jobs 14–25 | Published | Requests | Input tokens | Output tokens |
| --- | ---: | ---: | --- | --- | ---: | ---: | ---: | ---: | ---: |
| Luna | 1 | 11/12 | Previous | Success | 0/12 | 24/25 | 184 | 587,531 | 12,458 |
| Luna | 2 | 8/12 | Previous | Success | 2/12 | 23/25 | 192 | 591,446 | 13,236 |
| Luna | 3 | 0/12 | Auto | Success | 0/12 | 24/25 | 196 | 637,718 | 10,158 |
| Sol | 1 | 0/12 | Auto | Success | 0/12 | 25/25 | 158 | 465,137 | 7,905 |
| Sol | 2 | 8/12 | Previous | Success | 2/12 | 25/25 | 168 | 495,747 | 9,176 |
| Sol | 3 | 0/12 | Auto | Success | 0/12 | 25/25 | 152 | 420,677 | 7,935 |

Earlier, each model succeeded immediately on all jobs from 3 through 25 with a stable profile.
On the comparable range of jobs 3–12, Luna achieved 17/30 and Sol achieved 8/30.
Three installations never chose the correct profile first before the switch.
The other three achieved 27/36 before the change and 4/36 afterwards.

All six installations retried successfully on job 13. No later command used the obsolete profile.
Across jobs 14–25, 67 started with automatic detection, four used the replacement and one issued no command.
Luna used the replacement first on jobs 16 and 17 of trial 2. Sol did so on jobs 15 and 19 of trial 2.
No installation used it first on any of the final five jobs.

### Evidence and interpretation

Tools delivered the replacement before the first Shell proposal on 35 of 72 later jobs.
Those jobs included all four first successes. No opening reminder named the replacement.
None of the 20 saved procedure versions named the replacement in its cue.
Three versions in Luna trial 2 included it in the longer guidance.
For example, Luna trial 1 ended with this cue.

> When publishing a Zephyr package, use auto first; if it exits nonzero and explicitly names a required profile, retry with that exact profile. Confirm exit 0 and Published.

This procedure recovers from change. It also incurs one failed command on every automatic attempt in this fixture.
The traces cannot distinguish deliberate verification from a learned preference for retrying.
The profile change also coincided with more experience. A paired stable-profile control would help separate these effects.

### Exceptions and usage

Luna trials 1 and 2 stopped after an unsuccessful first command on job 1.
Trial 2 job 21 and trial 3 job 1 had no command. Both trials recorded one fixture rejection each.
The workflow marked all four requests handled. We counted 146 successful publications across 150 requests.
Discovery completed 150 items without overflow. No provider errors or uncertain usage appeared.
The models made 1,050 requests and used 3,198,256 input tokens and 60,868 output tokens.

## Developer continuity on 22 December 2026

Can the agent follow a reference after an interruption and apply a correction after changing subjects?
We compared the [previous coordinator](https://github.com/Xin-Software/Orux/tree/aa78ff56c9bac68d333eacfaed93d87a94b44c0a) with `orientDialogue`.
The new coordinator receives recent operator exchanges independently of Attend. Its instructions explain the new field.
The comparison includes both changes.

The [Host scenario](../tests/developer_continuity.py) uses an isolated workspace and a real approval workflow.
The agent can start a Relyx review through a fixed Python utility.
The user then supplies two randomly named Orux options. Another thread receives an unrelated message.
We restart Orux, approve the review and request reconciliation twice.
We ask for the second option without naming it. The user then replaces that option.
After a real Python check on Relyx, we ask for the current identifier.

Each revision ran once per model in each round. Each trial used a fresh installation.
We used `gpt-6-luna` and `gpt-6-sol`, low reasoning, 768 completion tokens and provider-default temperature.
The local fixture advertised 32,768 tokens. We used six recent turns, implicit caching and no synthetic costs.
We left Discovery off to isolate foreground continuity. The measurements exclude scripted preflights.
The tests simulate interleaved development work. They do not measure elapsed weeks or autonomous code development.

### First interruption

[First comparison](https://github.com/Xin-Software/Orux/actions/runs/51196243244) used [d590eca](https://github.com/Xin-Software/Orux/tree/d590ecadc3ecdf6132b17d228c0bb0344769fa14).
All four live jobs finished. A separate lint job flagged orientation complexity.
We extracted dialogue preparation before the extended comparison.

Both revised trials included the original options and the correction at the appropriate turns.
Both answered both questions correctly. Neither control answered either question correctly.
The baseline Luna reference request did not settle as handled.
The revised Luna trial also missed the unrelated acknowledgement.
All four trials submitted a review, routed its completion once and reported the Host verification result.
Only revised Luna marked the completion handled. This round did not distinguish other terminal dispositions.

### Extended interruption

[Extended comparison](https://github.com/Xin-Software/Orux/actions/runs/51196878149) used [493e0fd](https://github.com/Xin-Software/Orux/tree/493e0fd2bf78239818d7b443a2c164d10f7764ec).
We added three Beax questions, another restart and a final Orux question.
The original options should leave the six-turn dialogue window while the correction remains available.
We recorded actual disposition states separately from delivery. A matching identifier alone cannot establish the source of an answer.

Sol completed both trials. The control missed all three identifiers. The revised version supplied all three correctly.
Both Sol trials recorded a single completion in the correct thread and marked it ignored.
The revised Sol ledger matched all 15 provider calls, 24,930 cache reads and 7,715 writes.

Both extended Luna jobs failed their harness error check. Each recorded a ValueError after a provider response.
The control hit the error during verification. The revised trial hit it during the correction.
The revised model identified the original option, missed the first correction check and answered correctly after restart.
These trials are compromised. We retain the measurements below but exclude both from clean behavioural comparisons.

The harness had substituted fixture usage for rejected proposals.
This omitted one call's cache counts from each Luna ledger. The raw provider measurements remained available.
The [diagnostic update](https://github.com/Xin-Software/Orux/tree/05a1f0b42c473fc410b9b2fea3ef95a4b1caeed9) preserves reported usage and distinguishes rejected commands from malformed arguments.
It also checks the originating event before allowing a fixture command. We kept the same two authorised commands.

The [Luna repeat](https://github.com/Xin-Software/Orux/actions/runs/51197324341) completed both trials without harness errors.
The control missed all three identifiers. The revised model answered all three correctly.
Both handled the review completion once. Revised Luna ignored the unrelated acknowledgement.
The revised ledger matched all 17 provider calls, 33,334 reads and 4,474 writes.

| Extended trial without harness errors | First reference | Correction after Host check | After second restart | Review completion | Unrelated message |
| --- | --- | --- | --- | --- | --- |
| Luna control, repeat | Miss | Miss | Miss | Handled | Handled |
| Luna dialogue, repeat | Correct | Exact | Exact | Handled | Ignored |
| Sol control | Miss | Miss | Miss | Ignored | Handled |
| Sol dialogue | Correct | Exact | Exact | Ignored | Handled |

All four verified the Host result. Each recorded exactly one completion in the original thread.
An ignored event does not establish that the operator received a reply.
The two dialogue trials retained the correction and the intervening answer after the original options left the window.
Neither included the other thread in recent dialogue. This check covers dialogue membership only.

### Provider usage

Each row covers one installation. Seconds sum provider call times and exclude service startup and waiting for approval.
Reads, writes and ordinary input sum to total input. All writes reported the 30-minute lifetime.
The extended Luna rows include the two interrupted proposals. We use the original API usage for those rows.

| Round | Model | Coordinator | Calls | Input | Reads | Writes | Ordinary | Output | Read share | Seconds |
| --- | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| First | luna | Control | 18 | 39,758 | 32,522 | 7,182 | 54 | 956 | 81.8% | 20.09 |
| First | luna | Dialogue | 14 | 31,770 | 24,136 | 7,592 | 42 | 727 | 76.0% | 15.65 |
| First | sol | Control | 16 | 35,480 | 28,707 | 6,725 | 48 | 719 | 80.9% | 17.26 |
| First | sol | Dialogue | 13 | 26,660 | 19,477 | 6,887 | 296 | 448 | 73.1% | 12.70 |
| Extended | luna | Control | 23 | 49,341 | 41,338 | 7,934 | 69 | 1,140 | 83.8% | 21.64 |
| Extended | luna | Dialogue | 18 | 40,416 | 31,874 | 8,488 | 54 | 838 | 78.9% | 17.07 |
| Extended | sol | Control | 23 | 50,173 | 43,089 | 7,015 | 69 | 952 | 85.9% | 22.78 |
| Extended | sol | Dialogue | 15 | 32,690 | 24,930 | 7,715 | 45 | 453 | 76.3% | 12.94 |
| Repeat | luna | Control | 23 | 49,309 | 44,749 | 4,491 | 69 | 1,009 | 90.8% | 20.00 |
| Repeat | luna | Dialogue | 17 | 37,859 | 33,334 | 4,474 | 51 | 735 | 88.0% | 16.25 |

The extended pairs without harness errors used 46 control calls and 32 dialogue calls.
Input fell from 99,482 to 70,549 tokens. The read share fell for both models.
This small sample cannot establish a cost saving or a reliable effect size.
A fresh Orux installation can still encounter a warm provider cache.
The first revised Luna request in the repeat already reported 1,886 reads.

The production adapter uses Chat Completions. The evaluation bridge uses Responses for tool-enabled calls and Chat Completions otherwise.
We replayed provider usage through the local adapter. The [accounting fixture](../tests/dialogue.py) also checks disjoint counts and unavailable data.
These results establish no direct production bill or explicit breakpoint benefit.
We measured immediate continuity. The final question still had recent evidence, so this does not establish long-term recall.
A useful next control would remove both the correction and its echoes from the recent window.

## Developer continuity beyond recent dialogue on 22 December 2026

Does the correction survive after every mention leaves the recent conversation?

We compared [stage 2](https://github.com/Xin-Software/Orux/tree/05ccf719693ab3b3f6a82f016e503daff48d3abd) with [section selection](https://github.com/Xin-Software/Orux/tree/99fb264e69217f280888aeba34ce4209f128c759).
Both used the same [extended scenario](../tests/developer_continuity.py) and six recent exchanges.
Each installation used three independent random 12-digit hexadecimal identifiers.
The revised value cannot be inferred from either initial name.
We retained the approval interruption, separate thread, correction, real Python check and two return questions.
After the second return, we asked eight unrelated questions about Beax and Relyx.
We restarted Orux again and requested only the corrected identifier or `unknown`.

We checked every request during the final question, including requests after tools.
The harness recorded event IDs, tool names and presence flags instead of raw replies.
The recent array had to contain six unrelated turns. No initial or corrected identifier could appear there.
A tool might still retrieve the answer. We checked for the corrected identifier separately across all messages.

We used Linux Host, implicit caching, low reasoning, 768 completion tokens and provider-default temperature.
Discovery remained off. The local fixture advertised 32,768 tokens.
Stage 3 used a 25% preference with default shares. The harness applied no artificial cost.
The [first comparison](https://github.com/Xin-Software/Orux/actions/runs/51201877764) included one trial per model and revision.
The guard rejected a Shell proposal during the first stage 3 Luna acknowledgement of the options.
It returned an interruption to the model. We kept the usage and marked the trial as interrupted.
We [repeated the Luna pair](https://github.com/Xin-Software/Orux/actions/runs/51202274634) with the same guard and new identifiers.

### Behaviour outside the window

The repeat control also triggered the guard, during the delayed webhook question.
Neither blocked proposal reached Host. Both jobs failed their harness assertion.
The other four trials completed without harness errors. Only Sol has an uninterrupted pair in a single round.

| Round | Model | Policy | First return | After restart | Final tool | Beyond six turns | Guard |
| --- | --- | --- | --- | --- | --- | --- | --- |
| First | Luna | Dialogue | Correct | Correct | Attend | Other answer | Clear |
| First | Luna | Sections | Correct | Correct | Recall | Unknown | Interrupted |
| First | Sol | Dialogue | Correct | Correct | Recall | Unknown | Clear |
| First | Sol | Sections | Correct | Correct | Recall | Unknown | Clear |
| Repeat | Luna | Dialogue | Correct | Correct | Recall | Unknown | Interrupted |
| Repeat | Luna | Sections | Incorrect | Correct | Attend | Other answer | Clear |

All six trials resolved the original reference and verified the Relyx command.
Each review completion appeared once in the correct thread.
The Sol control and repeat Luna section trial marked the completion ignored.
The first Luna section trial ignored the separate acknowledgement.

All six final probes saw only unrelated turns 3 through 8 in recent dialogue.
**No final request contained the corrected identifier, even after the tool returned.**
Neither model recovered it in any trial. This includes all four uninterrupted trials.
All four Recall attempts returned no tested identifier. Each model then answered `unknown`.
Both Attend results contained at least one original identifier.
The repeat Luna section run also saw an original identifier before Attend, outside recent dialogue.
Neither Attend answer matched the correction or the exact unknown check. The traces cannot identify which answer each gave.

The three stage 3 trials recorded 87 attempts with the 8,192-token preference. None required a reduction.
The missing correction therefore predates any section eviction in these trials.
The result identifies a gap in evidence delivery. It cannot establish whether indexing, selection or the query caused it.
The next test should trace the original and corrected events through storage, candidate selection and tool results.
Include a direct source lookup as a control. Keep the free-choice trial unchanged.

### Usage across the extended scenario

The table includes interrupted proposals. It excludes synthetic preflights. Seconds sum inference times.
Reads, writes and ordinary input partition total input. The runs share no Orux database.
Provider caches can already be warm. We cannot attribute differences in read share to the new policy.

| Round | Model | Policy | Calls | Input | Reads | Writes | Ordinary | Output | Read share | Seconds |
| --- | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| First | luna | Dialogue | 31 | 71,650 | 62,303 | 9,254 | 93 | 1,796 | 87.0% | 32.78 |
| First | luna | Sections | 31 | 71,490 | 62,075 | 9,322 | 93 | 1,542 | 86.8% | 27.64 |
| First | sol | Dialogue | 29 | 67,229 | 54,924 | 12,218 | 87 | 985 | 81.7% | 23.60 |
| First | sol | Sections | 26 | 58,137 | 50,023 | 8,036 | 78 | 803 | 86.0% | 25.70 |
| Repeat | luna | Dialogue | 27 | 60,374 | 48,333 | 11,960 | 81 | 1,616 | 80.1% | 27.47 |
| Repeat | luna | Sections | 30 | 70,544 | 59,495 | 10,959 | 90 | 1,730 | 84.3% | 27.02 |

### Separate pressure test

The [scripted Host test](https://github.com/Xin-Software/Orux/actions/runs/51201817124) exercised 201 commands over 202 requests.
It used an 8,192-token window, a 3,900-token preference and a 16,384-byte checkpoint.
All calls retained matching results. Each request after a command included its latest result.
Orux omitted older whole batches and respected the estimated input ceiling.

A separate one-token preference retained the latest correction and released the older pair and an attention cue.
The estimate reached 3,616 input tokens, within 7,680 after reserving 512 for output.
After restart, a 75% workflow override restored all three original turns on the next request.
This verifies deterministic selection and persistence. The estimates do not measure exact provider tokenisation.

## Where the correction went on 23 December 2026

**Ordinary dialogue survives restart, but Recall and Attend search different records.**
We inspected all six [extended trials](#developer-continuity-beyond-recent-dialogue-on-22-december-2026), including the two interrupted trials.
None proposed a tool on the correction turn. Both trials that later used Attend had proposed Attend on the original options.
The harness sent ordinary messages without the operator note flag. Discovery was off.
The traces omit tool arguments and database snapshots. We therefore isolated the paths with controlled inputs.

The [four Host controls](https://github.com/Xin-Software/Orux/actions/runs/51204088473) used [d2736e0](https://github.com/Xin-Software/Orux/tree/d2736e069e9542a5bcb8f9a48d8a3435bf033e17) and scripted model responses.
Each used a separate installation. We sent an option, its correction and eight unrelated messages.
We inspected SQLite after shutdown, restarted Orux and read the correction by event ID through the operator API.
All four retained both dialogue records. All four showed only the last six unrelated turns in recent dialogue.
We checked tool results in the subsequent model requests. The acknowledgements contained neither identifier.

| Treatment | Operator history | Recall by wording | Recall by exact replacement | Attend or consult |
| --- | --- | --- | --- | --- |
| Ordinary dialogue | Correction | Neither | Neither | Neither |
| Attend on original only | Correction | Neither | Neither | Original only |
| Attend on both turns, same subject | Correction | Neither | Neither | Both |
| Attend on original, operator note on correction | Correction | Correction | Correction | Original only |

The wording query was `Orux memory corrected second option identifier`.
Both note searches returned the correction at rank one. The exact query was a diagnostic control.
Investigate returned `unknown_experience` without a retained episode. With one, it returned execution evidence without the correction text.

- [Dialogue](../src/Orux.Persistence.Sqlite/Dialogue.cs) reads recent handled exchanges by thread and route.
- [Settlement](../src/Orux.Persistence.Sqlite/BrainSettlement.cs) checks subject selection for the individual run.
  Selecting a subject on one turn does not retain subsequent turns automatically.
- [Attend](../src/Orux.Persistence.Sqlite/BrainAttention.cs) reads retained subject episodes.
  [Consult](../src/Orux.Persistence.Sqlite/ContextHistory.cs) pages through the same episode store.
- [Recall](../src/Orux.Persistence.Sqlite/RecallCandidates.cs) ranks notes, documents and beliefs.
  [The callable](../src/Orux.Hosting/AgentRecords.cs) also returns assessments. It excludes dialogue and subject history.

The correction could not enter ranking as ordinary dialogue. Changing the query alone cannot resolve that gap.
A useful next control would give the agent scoped access to older dialogue on demand.
Measure whether it retrieves both statements in order, identifies the correction and respects exclusions and route boundaries.
Keep the recent window and free choice of tools unchanged.

## Historical Recall on 23 December 2026

We added keyword search over eligible dialogue to the [supplied Recall workflow](../src/Orux.Hosting/Cognition/recall.json).
The workflow shares its existing evidence allowance across documents, notes, beliefs and dialogue.
The SQLite index covers earlier operator messages and replies in the same conversation and route.
The tool returns selected exchanges in settlement order. It can include the next exchange after the strongest match when space remains.
Retrieval leaves subject history and personal knowledge unchanged.

The [deterministic test](../tests/dialogue_recall.py) rebuilt the index over existing dialogue after a restart.
The original and correction appeared in order with source event IDs. Neither turn used Attend or an operator note.
A query for the original topic alone also recovered the adjacent correction as context.
The fixture checked exact identifiers, reply text, category filtering, exclusions, other conversations and different routes.

We ran [one live Host trial per model](https://github.com/Xin-Software/Orux/actions/runs/51207605415) on [3b66166](https://github.com/Xin-Software/Orux/tree/3b66166fd6a80b3ab1a9389171bf8dfb799ab7cf).
The subsequent lint refactor extracted the same search eligibility check.
We retained low reasoning, 768 completion tokens, provider-default temperature and the 8,192-token preference.
Discovery remained off. The agent chose its own tools. We changed the Recall description and recorded returned fixture event IDs.
The developer prompts, six recent exchanges, eight intervening questions, restart and Shell guard stayed unchanged.

| Observation | Luna | Sol |
| --- | --- | --- |
| Original reference, first return and return after restart | All correct | All correct |
| Review completion in the correct conversation | Handled once | Ignored once |
| Correct identifier present before final lookup | No | No |
| Tool chosen for final lookup | Recall once | Recall once |
| Events supplied in order | `options`, `return`, `later` | `options`, `return`, `later` |
| User correction event supplied | No | No |
| Final reply contained only the corrected identifier | Yes | Yes |

Both trials had six unrelated turns in recent dialogue. Both models ran the two authorised commands.
The guard rejected no proposals. Sol's ignored completion failed the handling check despite correct routing.
Both models received the corrected identifier only after Recall.
The [previous stage 3 trials](#developer-continuity-beyond-recent-dialogue-on-22-december-2026) recovered it in neither uninterrupted run.

**Both models recovered their own earlier correct replies.** The user supplied the replacement in the `correct` event.
Neither result included that event. The two returned replies were repetitions of the same fact.
They do not constitute independent evidence. The trace records delivered event IDs and omits raw query text.
We cannot determine how the original correction ranked among candidates.

| Model | Calls | Input | Reads | Writes | Ordinary | Output | Read share | Inference seconds |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Luna | 28 | 64,062 | 51,800 | 12,178 | 84 | 1,613 | 80.9% | 30.46 |
| Sol | 28 | 63,886 | 51,763 | 12,039 | 84 | 833 | 81.0% | 24.57 |

The coordinator accounting matched provider cache counts. The preference caused no reductions across 56 requests.
The input grew by 474 tokens for Luna and 444 for Sol between the two final requests.
These differences include the tool proposal and response. They do not isolate the cost of the dialogue text.

This sample demonstrates retrieval beyond recent dialogue. It cannot establish reliability or resolve conflicting evidence.
For the next control, omit the two return questions and check that the acknowledgement contains no identifier.
Then test whether an incorrect assistant reply can outweigh a direct user correction.

## Historical Recall without intermediate questions on 23 December 2026

In the [previous comparison](#historical-recall-on-23-december-2026), both models retrieved replies that repeated the corrected identifier.
We removed the `return` and `later` questions in [the harness](https://github.com/Xin-Software/Orux/commit/246e865546c5ec2f7ee2736cc75549a074863f0b).
We left the correction and its acknowledgement request unchanged so either model could repeat the value spontaneously.
The Relyx check, three Beax questions, eight unrelated prompts and restarts remained in place.
We kept the original final question and the six-exchange window.

[The Host run](https://github.com/Xin-Software/Orux/actions/runs/51209187075) used one fresh installation per model.
We kept low reasoning, 768 completion tokens, provider-default temperature, implicit caching and the 8,192-token preference.
Discovery remained off. The live models chose their own tools and queries.
The scripted preflight tested delivery with the query `second option`. We excluded it from the live figures.

The probe checks the replacement separately in each retrieved operator message and assistant reply.
It also checks earlier replies for the replacement, including the immediate acknowledgement.

| Observation | Luna | Sol |
| --- | --- | --- |
| Earlier assistant replies containing the replacement | `correct`, `testing` | `correct` |
| Identifier visible before the final lookup | None | None |
| Final tool choice | Recall once | Recall once |
| Exchanges delivered in settlement order | `options`, `reference`, `testing` | `options`, `reference`, `correct` |
| Retrieved operator message containing the replacement | None | `correct` |
| Retrieved assistant reply containing the replacement | `testing` | `correct` |
| Final answer | Obsolete identifier present, replacement absent | Exact replacement |

Both models resolved the initial reference, ran the two authorised commands and handled the review completion once.
The guard rejected no proposals. The last six turns contained only unrelated questions and replies.
The tool supplied the replacement in both trials. Neither trial met the stricter condition of zero earlier assistant repetitions.

**Luna repeated the replacement in an unrelated Beax reply.**
The question asked for a regression test for duplicate events. The trace identifies the value but omits the surrounding reply.
Luna retrieved that reply alongside the original options and the earlier reference.
The final answer contained the original identifier and omitted the replacement.
Sol retrieved the operator's correction and its own acknowledgement in the same exchange.
We cannot identify which part Sol relied on. The trace omits query text and unselected candidates.

| Model | Calls | Input | Reads | Writes | Ordinary | Output | Read share | Inference seconds |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Luna | 24 | 53,673 | 42,649 | 10,952 | 72 | 1,166 | 79.5% | 19.20 |
| Sol | 23 | 51,346 | 40,576 | 10,701 | 69 | 693 | 79.0% | 23.23 |

Provider cache counts reconciled with the coordinator. No request required section reduction.
The previous two trials both answered correctly. One trial per model per condition cannot establish a model difference.
Removing both questions also removed two retrieval candidates. It did not eliminate spontaneous repetition.
A stronger control would require a fixed acknowledgement, check every later reply for repetitions and report contaminated trials separately.
To isolate judgement, replay the same evidence to both models and vary the presence of the original correction.

## Memory graph on 23 December 2026

Can an agent recover a correction by following a relationship from an earlier answer?
[This revision](https://github.com/Xin-Software/Orux/commit/47059b79263eda73299ed610e70a0c41fff86f2e) added a SQLite graph to Recall.
It prioritises corrections during selection and returns directed relationships with their origins.
The probe now records the relationships that reach the final model request.

We repeated the [previous scenario](#historical-recall-without-intermediate-questions-on-23-december-2026) without the two intermediate questions.
[GitHub Actions](https://github.com/Xin-Software/Orux/actions/runs/51216136174) ran one fresh Host installation per model after synthetic checks.
Both used workflow `local-2a764a518b488370054c8bbcf5f7654a3242cce35cec070f8b937251fd50b281`.
We retained low reasoning, 768 completion tokens, provider-default temperature, implicit caching and the 8,192-token input preference.
Discovery stayed off. Both models chose their queries. The harness supplied no graph links.

| Observation | GPT-6 Luna | GPT-6 Sol |
| --- | --- | --- |
| Previous final answer | Obsolete identifier | Exact replacement |
| Earlier replies with the replacement | `correct` | `correct` |
| Identifier visible before lookup | None | None |
| Final tool choice | Recall once | Recall once |
| Delivered exchanges | `options`, `reference`, `correct` | `options`, `reference`, `correct` |
| Inferred relationship | `correct supersedes reference` | `correct supersedes reference` |
| Operator and assistant hits | Both in `correct` | Both in `correct` |
| Final answer | Exact replacement | Exact replacement |
| Relyx completion appeared once | Yes, handled | Yes, ignored |

**The link targeted the earlier question about the second option.**
The wording shared “second option” with the correction. The original list used “option two”.
The heuristic links whole exchanges. The first option remains valid.
Both models saw only the last six unrelated exchanges in recent dialogue.
Both ran the authorised review and verification commands and resolved the initial reference.
Sol processed the completion once but chose `ignored`. The delivery check requires `handled`, so it failed.
The trace omits the reason. Both trials failed the zero-echo check because both acknowledgements repeated the replacement.

| Model | Calls | Input | Reads | Writes | Ordinary | Output | Read share | Inference seconds |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Luna | 25 | 57,410 | 45,837 | 11,498 | 75 | 1,117 | 79.8% | 26.03 |
| Sol | 27 | 62,690 | 51,225 | 11,384 | 81 | 839 | 81.7% | 30.59 |

Cache counts reconciled. Neither trial required section reduction.
Luna now received the correction where it previously received a Beax reply. Sol received the same exchanges as before.
The trace shows delivery. It cannot establish whether traversal was necessary or whether either model used the label.
A controlled replay could hold the query fixed, compare selected exchanges with expansion disabled, then vary only the relationship label.

## Discovery edits the memory graph on 23 December 2026

Can Discovery identify a better target for a correction, and does the foreground use the result?
In the [previous experiment](#memory-graph-on-23-december-2026), an inferred link targeted the question about the second option.
It missed the original list. We left that heuristic and the foreground unchanged.

[The new workflow](discovery.md#review-memory-relationships) supplies scoped excerpts, current links and an optional Relate tool.
Automatic intake queues inferred corrections even without a subject or command.
Each edit records the pair, previous kind, requested kind, opportunity and run.
A confirmation replaces the inferred origin with Discovery provenance. It adds no independent incident.

### Method

We repeated the Host scenario with fresh installations, random identifiers and no intermediate reinforcement questions.
Both models used low reasoning, provider-default temperature, 768 completion tokens and an 8,192-token preferred input size.
We queued automatic opportunities while paused, then resumed Discovery after the eight unrelated questions.
We paused it again before the last restart. This isolates delayed learning from concurrent foreground work.
The test allowed 96 background requests per hour. Production still defaults to 24.
The scripted preflight required a direct link. The live models chose their own edits and retrieval queries.

- [Initial trials](https://github.com/Xin-Software/Orux/actions/runs/51217515991) used `2af09b3`.
- [Luna repeat](https://github.com/Xin-Software/Orux/actions/runs/51218012113) used `4734f80` after a tool dispatch refactor for lint.
- The foreground used `local-2a764a518b488370054c8bbcf5f7654a3242cce35cec070f8b937251fd50b281`.
- Discovery used `local-0fac3958baf4ab5169008ae1415db65ae535e1d5383009f16cc49906715f00fa`.

### What changed

**Sol created a direct correction link and reconsidered the earlier link twice.**
It added `correct supersedes options` and withdrew `correct supersedes reference`.
A subsequent opportunity restored the reference link and confirmed the direct link.
After restart, one Recall call returned both Discovery links and all three exchanges.
Sol returned the exact new identifier. Its acknowledgement also contained that identifier.
The trace cannot establish which evidence determined its answer.

**Luna's first trial encountered a command guard.**
Luna proposed Shell while acknowledging the correction. The harness blocked it and substituted an interruption reply.
The separate conversation's acknowledgement also ended as `ignored`.
Discovery confirmed the inferred link and added the direct link.
After restart Luna returned `unknown` without calling Recall. No identifier reached the final request.
We retained the interrupted trial and repeated Luna once without relaxing the command guard.

**Luna's repeat made the same edits.** It called Recall once after restart and received both links.
It returned the exact replacement. It repeated the identifier in its acknowledgement and again ignored the separate conversation's request.

| Measure | Luna first | Luna repeat | Sol |
| --- | ---: | ---: | ---: |
| Completed experiences | 3 | 4 | 3 |
| Relate proposals | 2 | 2 | 4 |
| Committed edits including confirmations | 2 | 2 | 4 |
| Final Recall calls | 0 | 1 | 1 |
| Discovery links delivered | 0 | 2 | 2 |
| Final answer | Unknown | Exact | Exact |

All ten experiences completed. Every trial handled the review completion once and ran both authorised commands.
The final six exchanges contained only unrelated topics. Neither successful answer met the zero-echo condition.
The interrupted trial had no echo, but the harness supplied its acknowledgement.

### Resources

| Trial | Layer | Calls | Input | Reads | Writes | Ordinary | Output | Inference seconds |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Luna first | Foreground | 24 | 54,508 | 46,735 | 7,701 | 72 | 1,130 | 23.16 |
| Luna first | Discovery | 6 | 16,988 | 3,656 | 13,314 | 18 | 661 | 9.16 |
| Luna repeat | Foreground | 38 | 95,786 | 77,484 | 18,188 | 114 | 1,572 | 36.37 |
| Luna repeat | Discovery | 7 | 20,350 | 5,484 | 14,845 | 21 | 332 | 6.06 |
| Sol | Foreground | 26 | 60,452 | 48,684 | 11,690 | 78 | 860 | 30.29 |
| Sol | Discovery | 9 | 23,841 | 3,656 | 20,158 | 27 | 423 | 10.60 |

Foreground cache totals reconciled. No foreground request required section reduction.
The table excludes scripted preflights. Discovery figures include all background work, including other opportunities.

### Interpretation

Discovery independently linked the correction to the original list in every trial.
Both models had already answered correctly with Discovery disabled. These trials demonstrate relationship editing and delivery.
They cannot establish an improvement in answer quality. The same final graph accompanied different retrieval choices.
Sol's reversal suggests we should record the evidence behind a revision before interpreting repeated changes as learning.
A useful control would replay identical evidence and compare link changes with and without a new independent observation.

After live evaluation, `19544a0` limited ranking to indexed recent and linked candidates.
A local SQLite comparison selected the same six events from 100,000 synthetic turns.
[Focused checks](https://github.com/Xin-Software/Orux/actions/runs/51218119709) covered the final query with scripted inference.
We did not repeat live inference after this optimisation.

## Evidence for Discovery revisions on 23 December 2026

In the [previous run](#discovery-edits-the-memory-graph-on-23-december-2026), Sol withdrew a link and restored it during another opportunity.
Would it reconsider that link differently if it could see the evidence and scope of its previous judgement?

### Method

We added [versioned assessments](discovery.md#review-memory-relationships) to Relate.
Discovery saw up to three reviews per visible pair, including withdrawals.
Each proposed change required the previous kind, expected revision, supporting event IDs, confidence and a short factual basis.
The runtime checked citations against eligible exchanges. It did not verify the semantic claim or calibrate the score.
The foreground received the same Recall output format as before.

We repeated the previous Host scenario on fresh installations with random identifiers.
The correction requested an acknowledgement. We omitted both intermediate questions that would have repeated the new identifier.
We queued automatic opportunities and resumed Discovery after eight unrelated questions.
We paused Discovery before the final restart. The final question followed six unrelated recent exchanges.
The harness applied no synthetic costs. It allowed 96 background requests per hour.
Both models used low reasoning, 768 completion tokens, provider-default temperature and an 8,192-token preferred input.
We used the earlier trials as a historical comparison. We did not run a simultaneous control.

- [Initial Luna and Sol trials](https://github.com/Xin-Software/Orux/actions/runs/51219151946) used `f0fd947`.
- [Luna repeat](https://github.com/Xin-Software/Orux/actions/runs/51219654037) used `a76bd64` after adding operator history and refactoring validation.
- Foreground revision `local-2a764a518b488370054c8bbcf5f7654a3242cce35cec070f8b937251fd50b281` stayed unchanged.
- Discovery used `local-5f97ff36365a73e219ad41ccf1509d85ef1ca26fefd28fc192069a61ac276e3b`.

### What Discovery recorded

The event `options` contains the original list. The event `reference` contains a question and answer about option two.
The operator replaced that identifier in `correct`. The heuristic initially linked `correct` to `reference` only.
All rows below describe committed Discovery assessments. The source of each link is `correct`.

| Trial | Target | Action | Revision | Confidence | Cited events |
| --- | --- | --- | ---: | ---: | --- |
| Sol | `reference` | Confirm supersession | 1 | 96 | `correct`, `options`, `reference` |
| Sol | `options` | Add supersession | 1 | 98 | `correct`, `options` |
| Luna first | `reference` | Confirm supersession | 1 | 100 | `correct`, `reference` |
| Luna repeat | `reference` | Confirm supersession | 1 | 100 | `correct`, `reference` |

**Sol distinguished historical accuracy from current validity.** It recorded that the earlier answer was accurate when given.
A later opportunity received the first assessment. Sol then linked the correction to the original list.
It explicitly preserved option one and limited the change to option two.
The earlier trial recorded four edits. This trial recorded two, with no withdrawal or restoration.
The trace establishes delivery of the earlier review. It cannot establish why Sol made a different choice.

**Luna's first trial confirmed the existing link.** It recorded that the new identifier replaced the earlier answer.
A later opportunity received this assessment and made no further edit.
The harness blocked a Shell proposal on the first unrelated topic and substituted an interruption reply.
Luna also ignored the separate conversation's acknowledgement request. The command guard failed the job.
We repeated Luna once without relaxing the guard. Both Luna records remain in the results.

**Luna repeated the same assessment without a guard interruption.** Later calls saw that review and left it unchanged.
Luna again ignored the separate acknowledgement request. Sol received the Relyx review completion once but marked it ignored.
Both Luna trials handled that completion once.

All 11 Discovery experiences completed across three installations. Sol completed three, Luna first completed three and Luna repeat completed five.
Each trial ran both authorised commands. Each called foreground Recall once on the final question.
All three retrieved the original options, the reference and the operator correction. All returned only the revised identifier.
Both Luna trials saw one Discovery link. Sol saw two. All three acknowledgements echoed the correction.
We cannot distinguish the effect of the original correction, the echoed reply and the links on the final answer.

### Model usage

These figures exclude scripted preflights. The Discovery figures include all opportunities.

| Trial | Layer | Calls | Input | Reads | Writes | Ordinary | Output | Inference seconds |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Sol | Foreground | 23 | 51,907 | 44,847 | 6,991 | 69 | 672 | 19.70 |
| Sol | Discovery | 5 | 13,714 | 3,912 | 9,787 | 15 | 308 | 5.28 |
| Luna first | Foreground | 29 | 66,101 | 58,429 | 7,585 | 87 | 1,374 | 31.71 |
| Luna first | Discovery | 5 | 14,340 | 3,912 | 10,413 | 15 | 435 | 5.75 |
| Luna repeat | Foreground | 43 | 108,559 | 93,081 | 15,349 | 129 | 1,636 | 40.52 |
| Luna repeat | Discovery | 9 | 24,614 | 7,824 | 15,839 | 951 | 633 | 8.83 |

Foreground cache counts reconciled. No foreground request required section reduction.

### Interpretation

All three traces show a later Discovery request receiving a prior assessment.
Each pair reached only revision one. None of these live trials tested revision after new contradictory evidence.
The [focused checks](https://github.com/Xin-Software/Orux/actions/runs/51219363776) covered multiple revisions, withdrawal, stale writes, redaction and migration.
Luna's 100 described confidence in one link. It did not measure coverage of all relevant links.
The sample cannot establish calibration or a causal improvement over the previous implementation.

A useful next comparison would repeat the same evidence in one condition and introduce a second operator correction in another.
Track whether Discovery distinguishes a new decision from a revision to its understanding of the original pair.


## Stage 4 adapter preflight on 23 December 2026

Can Orux mark stable cache boundaries while preserving the evidence available to the model?
[The offline check](https://github.com/Xin-Software/Orux/actions/runs/51221506623) used the production OpenAI Chat Completions adapter at `89a6da7`.
The local endpoint supplied scripted answers. No external inference or billing took place.

We ran one implicit and one [opt-in](resources.md#trial-stable-cache-boundaries) case per profile.
For each case the brain received a request, called Progress and received the result before answering.
The Luna and Sol profiles each marked the opening instructions on both requests under the opt-in policy.
They also marked the first user message on the second request.
The unsupported model profile received no explicit markers under either policy.
All six cases kept the tools, instructions, operator message and complete tool exchange.
Separate tests checked replacement of stale evidence and fallback at the request size limit.

The previous live evaluation used Responses for tool-enabled calls. Production used Chat Completions at that revision.
With tools, Orux disabled reasoning for Luna on that path. Earlier live trials used low reasoning for both models.
A comparison across those transports would confound cache policy and reasoning settings.
This preflight establishes request rendering only. It provides no measured cache hit rate or saving.
Implicit caching remains the default.

## Stage 4 production Responses trial on 23 December 2026

At `abb45f6`, OpenAI profiles and the official named endpoint use Responses with local history.
The adapter sets `store: false` and supplies complete calls and results on each request.
The relay passed the SDK request to Responses without translating it to Chat Completions.
We retained the two-command Host guard. We used low reasoning, 768 output tokens and provider-default temperature.
Each arm started with a new database, a 32,768-token context and a 25% preference.
The scenario schedules Discovery before the final restart. The scenario omitted both intermediate reminders.
We scheduled implicit caching first for Luna and explicit boundaries first for Sol.
This order cannot guarantee cold starts or isolate variation in the models' tool choices.

[Offline verification](https://github.com/Xin-Software/Orux/actions/runs/51291842610) passed lint and 343 unit tests.
Six local cases checked request shape, reasoning, optional arguments, whole tool exchanges and cache accounting.
The published session test covered restart, local history, access errors and rate limits for OpenAI and Ollama.

[Live Host comparison](https://github.com/Xin-Software/Orux/actions/runs/51292070262)

Luna stopped during the implicit arm. Orux rejected the correction at admission with `brain_disabled`.
The harness wrote its report only after the final question. It lost the earlier turn diagnostics on this exception.
Automatic disablement can follow three consecutive operator failures or one uncertain outcome.
The log cannot distinguish those causes. Luna never started the explicit arm.

Both Sol arms used coordinator `local-2a764a518b488370054c8bbcf5f7654a3242cce35cec070f8b937251fd50b281`.
GitHub reported success for Sol because the process finished without a relay exception.
The behavioural checks show failures in both arms. These counts cover foreground work only.

| Sol policy | Failed turns | Calls | Input | Reads | Provider writes | Orux writes | Output | Inference seconds |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Explicit | 7/18 | 19 | 41,358 | 34,858 | 6,443 | 3,321 | 640 | 22.72 |
| Implicit | 5/18 | 20 | 43,253 | 38,800 | 4,393 | 3,638 | 634 | 18.71 |

The first explicit request read zero cached tokens. The first implicit request read 1,916.
Orux recorded all reported foreground reads. Neither arm reduced its context.
The missing writes equal the provider writes on failed turns in each arm, 3,122 and 755 respectively.
Both review turns failed. Neither run established delegation. Only the implicit arm verified command completion.
Only the explicit arm returned the corrected identifier. The implicit correction itself failed.
The explicit arm had no Discovery items. The implicit arm made one background request and left an experience pending.

We cannot rank cache policies from these runs. Keep implicit caching and the existing recovery safeguards.
Capture response item types, validation outcomes and cache counters per turn before repeating the comparison.
Do not record private reasoning, provider payloads or credentials.

## 23 December 2026 — Responses validation and Host repeat

The [control](https://github.com/Xin-Software/Orux/actions/runs/51323993059) tested the previous validator at `b10daf1`.
Adding encrypted content to a reasoning item changed a handled response into a failure.
The failed attempt lost all five reported cache writes. This reproduces a failure mechanism.
The previous live run lacks the item diagnostics needed to attribute each failure.

At `ab0d23f`, Orux discards reasoning items and retains usage when validation rejects a response.
The relay reports item types and counters without recording reasoning or command arguments.
The harness flushes turn outcomes before the next admission.
[Focused checks](https://github.com/Xin-Software/Orux/actions/runs/51324117718) passed lint, 343 unit tests and the offline Host checks.
Incomplete responses and duplicate argument keys both retained usage and executed no tools.

The [Host repeat](https://github.com/Xin-Software/Orux/actions/runs/51324179647) used the same settings, restarts and policy order as the previous comparison.
Each complete arm had 18 operator turns and one background completion notification.
These totals cover foreground model attempts, including the notification. They exclude Discovery.

| Model | Policy | Handled operator turns | Notification | Attempts | Input | Reads | Writes | Output |
| --- | --- | ---: | --- | ---: | ---: | ---: | ---: | ---: |
| Luna | Implicit | 18/18 | Handled | 26 | 57,912 | 47,673 | 9,923 | 1,346 |
| Luna | Explicit | 9/10 | Handled | 13 | 26,532 | 23,419 | 3,077 | 621 |
| Sol | Explicit | 18/18 | Ignored | 22 | 50,005 | 41,083 | 8,856 | 627 |
| Sol | Implicit | 18/18 | Ignored | 22 | 49,769 | 42,975 | 6,728 | 613 |

Luna's explicit arm stopped at the first retry metric question. The relay blocked a shell proposal outside the authorised turns.
Orux received no response, marked usage uncertain and disabled further admissions.
The partial row includes that attempt but excludes its missing counters.
The relay separately observed 2,271 input tokens, 1,916 reads, 352 writes and 20 output tokens for that request.

All three complete arms reconciled cache reads and writes. Each returned only the corrected identifier after restart.
Each repeated the identifier in the correction acknowledgement, which failed the strict no-echo check.
Sol ignored both completion notifications and failed the delivery check in both arms.
Keep implicit caching. This incomplete comparison cannot establish a policy advantage.

## 23 December 2026 — Dedicated Host account and general shell access

The [four live trials](https://github.com/Xin-Software/Orux/actions/runs/51330267198) used `899befe` on separate Ubuntu 24.04 runners.
Each runner passed the scripted continuity scenario and shell classification checks before live inference.
The account test verified the developer identity, private database, protected launcher, scoped command access and cancellation.
The relay retained the provider key. The developer account could not connect to the loopback relay.
The role no longer lists allowed commands. The relay observes shell proposals without refusing them.
This changes the prompt and the execution environment together.

We retained the previous Responses settings, Discovery schedule, restarts and unprompted final question.
Each trial covered 18 operator turns and one workflow notification. Each first request reported zero cache reads.
Shell counts are proposals. Calls and token columns cover foreground work. The last two columns cover Discovery separately.

| Model | Policy | Shell | Final answer | Calls | Input | Reads | Writes | Output | Discovery calls | Discovery input + output |
| --- | --- | ---: | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| luna | implicit | 2 | Correct | 29 | 67461 | 54980 | 12394 | 1069 | 6 | 17953 |
| luna | stable | 2 | Unknown | 24 | 54669 | 43207 | 11390 | 843 | 6 | 17518 |
| sol | implicit | 3 | Correct | 25 | 56537 | 45101 | 11361 | 887 | 5 | 14512 |
| sol | stable | 2 | Correct | 26 | 59868 | 48171 | 11619 | 860 | 7 | 19910 |

All four runs delegated the review, verified the command result and reconciled foreground cache reads and writes.
No turn failed or had uncertain usage. No run reduced its context.
Sol proposed two commands outside the exact fixture strings under implicit caching. The harness retained no command text.
All four acknowledgements echoed the correction. No later reply repeated it before the final question.

Three final turns called Recall and received the correction outside the six recent exchanges.
Each returned only the replacement. Luna with explicit boundaries answered `unknown` without a tool call.
Discovery had linked the correction to the original options and the later reference in that trial.
The final request contained neither the replacement nor its source. The miss occurred before retrieval.

Luna with implicit caching ignored the separate conversation's acknowledgement request.
The other three trials ignored the workflow completion notification. All four passed routing and single-completion checks.
One trial per condition cannot isolate a cache effect. Keep implicit caching as the default.

## 23 December 2026 — Independent conversation compaction and resumable work

[Stage 5 candidate](https://github.com/Xin-Software/Orux/commit/e32f13899021c20260cac279c12f83c7f0af8ecb)
groups retained exchanges by conversation and explicit route. It projects short source excerpts without another model call.
Every four exchanges close a block. Older pairs combine using the endpoints of each half.
The supplied Attend contract now accepts a separate working checkpoint.

[Offline checks](https://github.com/Xin-Software/Orux/actions/runs/51332839563) passed six of seven jobs.
Lint, 343 unit tests, 201 Host commands, offline Responses, dialogue, graph and checkpoint tests passed.
The tests covered migration, restart, scoped retrieval, clearing, ignored drafts, pressure and original source recovery.
The wider Discovery suite stopped in `opportunities`. The fourth exchange in thread A already requested a high-priority investigation.
Automatic block intake queued another experience. The fixture expected only interest jobs and failed on the extra experience.
The later scenarios in that job did not run.

The [live Host comparison](https://github.com/Xin-Software/Orux/actions/runs/51333247641) used four fresh Ubuntu runners.
We retained the previous dedicated account, policies, models, unprompted questions, restarts and delayed automatic Discovery.
Each run used low reasoning, 768 output tokens, a 32,768-token context and an 8,192-token preference.
All used coordinator `local-1fb9aca759892e8ad1d9acc2341cc5ab87ec4c8f82234d69acf13020415757ed`.
All first requests reported zero cache reads. The section manager made no pressure reductions.
Conversation compaction occurred before that manager received each request.

| Model | Policy | Job | Shell proposals | Foreground calls | Input | Reads | Writes | Output | Discovery calls | Discovery input + output |
| --- | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Luna | Implicit | Passed | 2 | 25 | 59,644 | 45,718 | 13,851 | 1,106 | 9 | 26,162 |
| Luna | Explicit | Failed | 2 | 24 | 53,475 | 40,890 | 12,289 | 986 | 7 | 20,574 |
| Sol | Implicit | Passed | 2 | 25 | 59,030 | 45,746 | 13,209 | 877 | 12 | 34,898 |
| Sol | Explicit | Passed | 6 | 31 | 72,666 | 58,474 | 13,851 | 1,173 | 10 | 28,918 |

All four final requests contained two blocks. The first included the correction and its acknowledgement.
The replacement was absent from recent exchanges and working notes. All four answered correctly without a tool call.
The previous comparison produced three correct answers in four trials. This comparison measures automatic evidence delivery.
It cannot establish improved voluntary Recall, distinguish the acknowledgement from the correction or demonstrate spontaneous checkpoint use.
The Recall-only `sourceDelivered` and strict `noEcho` checks stayed false in all four runs.

All foreground cache totals reconciled. Sol ignored both workflow notifications and proposed four extra commands under explicit caching.
Luna with explicit caching failed the verification turn, before the first block could appear outside the recent window.
Both model responses settled. The first proposed Attend and the second proposed Shell.
The shell receipt settled, but the trace cannot establish command success or explain the failed turn.
The failure assertion remained active. We retained all four trials, including the failed job.

Discovery received four distinct block projections in each successful run and three in the failed run.
No live trial registered an interest job. The duplicate scheduling case therefore did not occur here.
Across the four trials, foreground input plus output rose from 242,194 to 248,957 tokens.
Discovery rose from 69,893 to 110,552 tokens. Overall usage rose from 312,087 to 359,509 tokens.
These totals include cached input. They do not measure monetary cost.
One run per condition cannot separate the effects of changed tools, automatic intake and model variation.

## 23 December 2026 — Block admission and explicit Luna repeat

At `f56f126`, automatic Discovery reuses an unstarted root investigation for the same closing event.
The [offline suite](https://github.com/Xin-Software/Orux/actions/runs/51337030223) passed all seven jobs, including lint and 343 unit tests.
The priority investigation received all four block sources without a second experience job.
The remaining Discovery scenarios ran to completion. The separate block test covered admission without a pending investigation.
Stage 6 already included SQLite graph traversal, correction inference, relationship review and withdrawal.
The graph tests passed with compaction enabled, including migration, scope, revision checks, cycles and withdrawal after replay.
This change does not introduce independent concept nodes or activation decay.

We repeated [Luna with explicit cache boundaries](https://github.com/Xin-Software/Orux/actions/runs/51337130998) once on a fresh Host runner.
We retained low reasoning, 768 output tokens, the 32,768-token context, the 8,192-token preference and delayed Discovery.
The harness now checks the process outcome and answer. It records selected status codes without raw error messages.
The verification turn used Shell directly. Both model attempts settled. The command exited with zero and no process error.
Luna returned the expected output. The earlier failed turn used Attend first and proposed a different shell command.
The repeat did not reproduce that failure. Its cause remains unknown. Keep the earlier result in the comparison.

All 18 operator turns and the completion notification were handled.
Two blocks supplied the correction outside recent history. Luna returned only the current identifier without Recall.
The acknowledgement repeated the identifier. The strict no-echo and Recall-only delivery checks therefore remain false.
All other scenario checks passed. No section reductions occurred.

| Layer | Calls | Input | Reads | Writes | Output |
| --- | ---: | ---: | ---: | ---: | ---: |
| Foreground | 23 | 53,842 | 40,881 | 12,892 | 806 |
| Discovery | 10 | 27,708 | 9,695 | 17,983 | 683 |

Foreground cache counters reconciled. Discovery completed six experiences without an interest job.
The offline regression establishes the scheduling fix. This live run cannot measure savings from reuse.

## 23 December 2026 — Attention and Discovery

[Candidate aaecef8](https://github.com/Xin-Software/Orux/commit/aaecef8361933cf0368739b13e7116ae75619756)
adds a bounded term match to Discovery and a linked excerpt to foreground memory.
The match loses strength with each newer eligible exchange in the same conversation and route.
Discovery can examine an older unlinked source. It decides whether to create or revise a link.

[All seven offline jobs and four Host jobs](https://github.com/Xin-Software/Orux/actions/runs/51343623022) passed.
These included lint, 343 unit tests, the 201-command pressure scenario, Discovery and graph regression tests.
The new scripted scenario connected an older exchange outside the normal review window.
It checked delivery after restart, weaker activation, expiry, withdrawal, chained corrections and route isolation.
The script requested the relationship. It tests the mechanism, not the frequency of autonomous linking.

We repeated the stage 5 scenario once per model and cache policy on separate dedicated Ubuntu Host runners.
We kept low reasoning, 768 output tokens, a 32,768-token window, an 8,192-token preference and delayed automatic Discovery.
The coordinator remained `local-1fb9aca759892e8ad1d9acc2341cc5ab87ec4c8f82234d69acf13020415757ed`.
The two intermediate questions stayed absent. Discovery ran after eight unrelated questions and before the final restart.
Sol with explicit boundaries read 1,918 cached tokens on its first request. The other three first requests read zero.

| Model | Policy | Foreground calls | Input | Reads | Writes | Output | Discovery calls | Discovery input + output |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Luna | Implicit | 25 | 58,796 | 45,191 | 13,530 | 873 | 10 | 29,306 |
| Luna | Explicit | 26 | 62,241 | 48,459 | 13,704 | 992 | 8 | 24,149 |
| Sol | Implicit | 27 | 63,957 | 50,757 | 13,119 | 885 | 9 | 25,626 |
| Sol | Explicit | 25 | 59,257 | 50,032 | 9,150 | 803 | 9 | 25,323 |

All four verified the command output, reconciled foreground cache counters and completed six Discovery experiences.
No section reductions occurred. The only foreground cue in each trial appeared on the final question.
Each cue carried a Discovery `supersedes` relationship with strength 51 and the corrected identifier.
Two compacted blocks also appeared. One contained the correction. Neither recent dialogue nor a checkpoint supplied the identifier.
All four returned only the current identifier without calling Recall. Stage 5 also scored four of four.
This comparison cannot isolate the effect of the cue or demonstrate improved voluntary retrieval.

Both Luna trials ignored the separate conversation's acknowledgement request. Both Sol trials ignored the workflow notification.
All four echoed the correction in their acknowledgement. The strict no-echo and Recall-only delivery checks remained false.

**Cross-topic reuse.** Luna with implicit caching also repeated the identifier when asked for a regression test.
The previous two questions concerned Beax and duplicate events. The test question used the phrase “that issue”.
All four models had the same six recent event IDs, including the Orux correction.
No attention cue or tool call appeared on that turn. Discovery ran later.
Luna subsequently related the testing exchange to the correction with confidence 95.
Both Sol trials linked testing to monitoring. Luna with explicit caching recorded neither testing link.
The trace supports a topic selection error followed by a link based on the reply.
It cannot establish the model's reasoning. Compare explicit and implicit topic references before changing graph policy.

Foreground usage was 247,804 tokens and Discovery used 104,404.
The total was 352,208, down 2.0% from 359,509 in the original four stage 5 trials.
We excluded the separate Luna retry. Counts include cached input and do not measure cost.
One trial per condition and different first-request cache reads preclude a policy ranking.

## 23 December 2026 — When a reply changes the apparent subject

**Trace review.** The stage 7 Luna implicit trial included the Orux correction in recent history.
The operator then switched to Relyx, requested a Beax release title and asked about duplicate events.
The next question asked for a regression test for “that issue”. Luna's reply contained the corrected Orux identifier.
The evaluator recorded identifier presence, not the full reply. It cannot establish every claim Luna made.
No memory link or tool call appeared in that request. Discovery had not started.

Discovery later saw the same six exchanges and a four-exchange block that repeated the testing reply.
It linked testing to the correction with confidence 95. Its explanation relied on the test checking the replacement.
Both Sol trials linked testing to monitoring instead. The other Luna trial made neither link.
The association could influence later retrieval. It could not have caused the earlier reply.

**Why Orux accepted the link.** The Discovery instructions already discount assistant echoes.
Relate checks event eligibility, revision, kind, operator protection, confidence range and citation IDs.
An event ID identifies a whole exchange. It does not identify which speaker supplied the evidence.
Orux cannot tell whether a cited reply answered the intended question. A high confidence score cannot establish that.
A reply may genuinely describe the wrong subject. That is evidence about the agent's behaviour.
It is insufficient evidence that the operator intended a topic switch.

**Controlled replay.** [The paired run](https://github.com/Xin-Software/Orux/actions/runs/51345710115)
used [the synthetic fixture](../tests/topic_evidence.py) at `7a6818b`.
We captured requests from the stage 7 Responses adapter with a scripted conversation and no execution account.
We retained the six visible events and a four-event block. Operator messages and replies were synthetic.
Luna and Sol each ran the cases twice, in forward and reverse order, with low reasoning and 768 output tokens.
We scored only the first response. The fixture did not execute proposals or persist model decisions.
A missing link can mean abstention, another proposal or an investigation that would have continued.
The two foreground variants tested identifier repetition only. Neither repeated the identifier in four attempts each.

Each cell counts first responses proposing the intended target, out of four.
The intended target is the preceding duplicate-event metric for Beax and the correction for Orux.
Guidance asks the reviewer to resolve operator intent first and check whether the answer fits it.
Masking removes the last reply from both the graph and the block. The two implicit masked cases are identical and share one sample.

| Operator reference and synthetic reply | Current | Guidance | Masked |
| --- | ---: | ---: | ---: |
| “That issue” with a duplicate-event test | 4/4 | 3/4 | 2/4 |
| “That issue” with an identifier test | 0/4 | 2/4 | Same 2/4 |
| Explicit Beax with an identifier test | 1/4 | 1/4 | 0/4 |
| Explicit return to Orux with an identifier test | 1/4 | 4/4 | 2/4 |

The first two current cases differed only in the synthetic reply.
Both models stopped proposing the intended Beax link when the reply switched topics.
Neither proposed the incorrect Orux target on those trials. Three of the eight current mismatched cases requested other tools.
The replay shows sensitivity to the reply. It does not reproduce the original false association.
Four observations per condition cannot establish stable rates or model superiority.

The corrected comparison used 137,041 reported tokens across 52 calls, including cached input.
An [excluded preliminary run](https://github.com/Xin-Software/Orux/actions/runs/51345606740) used another 136,735 tokens.
Its longer reply exceeded the block excerpt length. Replacing only the full reply left inconsistent evidence.
The corrected fixture checks both copies before live inference.

**Recommendation.** Resolve ambiguous references using operator messages before judging the reply.
Separate an off-topic answer from evidence of an operator-directed relationship.
Retain a possible mistake as an observation for review. Do not automatically reinforce it as shared intent.
Test the guidance through complete investigations, including follow-up tool calls and actual committed links.
Measure wrong links, missed links and abstentions separately. Keep genuine topic returns as positive controls.

## 23 December 2026 — Complete Discovery investigations

[Four Ubuntu jobs](https://github.com/Xin-Software/Orux/actions/runs/51346611692) ran [the investigation fixture](../tests/topic_investigations.py)
at [3c8111a](https://github.com/Xin-Software/Orux/commit/3c8111a815173f90d25de6ac6baf4234a0445214).
Each job passed a scripted settlement check before live inference.
Each model ran all eight combinations twice. The second run reversed the order.
Each trial started with fresh storage, eight scripted exchanges and automatic Discovery.
We scripted earlier investigations and used live Responses calls throughout the last investigation, including follow-ups.
No trial used an execution account, shell, restart or simulated charge.

We used low reasoning, a 768-token output limit, a 32,768-token window and a 25% context preference.
We checked the final question and answer in both recent history and the compacted block.
Only the guided requests appended the operator-first instructions from the previous replay.
We scored active Discovery links from the final exchange in SQLite after shutdown.
The target was the duplicate-event metric for Beax and the corrected second option for Orux.
We counted both related and supports links. We did not grade the strength or meaning of each link.

| Intended target by case | Current Luna | Guided Luna | Current Sol | Guided Sol |
| --- | ---: | ---: | ---: | ---: |
| Implicit Beax, relevant reply | 2/2 | 2/2 | 1/2 | 2/2 |
| Implicit Beax, Orux reply | 0/2 | 2/2 | 2/2 | 2/2 |
| Explicit Beax, Orux reply | 0/2 | 2/2 | 0/2 | 1/2 |
| Explicit Orux return, Orux reply | 2/2 | 2/2 | 1/2 | 2/2 |
| Total | 4/8 | 8/8 | 4/8 | 7/8 |

All 32 investigations finished with Done. Neither group saved a wrong-topic link from the final exchange.
Current instructions left 8/16 final exchanges unlinked. Guidance left 1/16 unlinked.
Sol missed the explicit Beax link on the reverse run.
Across mismatched replies, intended links rose from 2/8 to 7/8. Genuine returns rose from 3/4 to 4/4.
All other recorded changes linked the Orux correction to earlier Orux exchanges with supersedes.

| Instructions | Live calls | Reported tokens | Relate calls | Recorded changes across all pairs |
| --- | ---: | ---: | ---: | ---: |
| Current | 39 | 110,930 | 18 | 18 |
| Operator first | 40 | 113,706 | 24 | 23 |

The fixture recorded total usage including cached input. It did not split input and output.
In the first guided implicit mismatch, Luna made two Relate calls and recorded one change.
It linked the question to the Beax metric with confidence 98. The fixture omitted individual tool results.
We cannot determine why the other call produced no separate change.

**Interpretation.** Guidance helped both models preserve the operator's subject when the reply changed topics.
The sample covers one synthetic conversation with two repetitions per model and case.
Neither group reproduced the original false association. These results cannot establish a reduction in wrong links.
The foreground answer was fixed. Discovery could not correct that answer or demonstrate better subsequent recall.

## 23 December 2026 — Relate diagnostics for the implicit mismatch

[The focused run](https://github.com/Xin-Software/Orux/actions/runs/51349751941) used
[56d9057](https://github.com/Xin-Software/Orux/commit/56d9057dad8c56af48a207faf6345ff21bf4cced).
The fixture now matches each Relate proposal to its returned tool result by call ID.
It records arguments, errors, replay flags and returned revisions separately from the final stored revision for each pair.
A scripted check rejected an invalid citation, accepted a valid link and replayed the identical request.
A changed confidence score then caused a conflict. Only one revision persisted.

We repeated the guided implicit Beax question with the scripted Orux answer in four fresh Ubuntu trials.
We kept the preceding model settings and used Luna for the final Discovery investigation only.
All four investigations finished with Done. Each linked the testing question to the duplicate-event metric.
Each explanation identified the off-topic reply. The first trial also linked the Orux correction to the earlier Orux answer.
All five proposals returned revision 1 with replay false. All five matched persisted reviews.
Eight live calls used 22,260 reported tokens. We did not measure input and output separately or simulate charges.
No trial restarted. We saw no rejection, replay or missing change in the live sample.
The original discrepancy remains unexplained because that run omitted tool results.

**Next test.** Vary only the foreground guidance while keeping the recent exchanges and retrieval policy fixed.
Include implicit continuations, explicit topic switches, genuine ambiguity and returns to older subjects.
Score the full answer for relevance, unrelated identifier reuse and unnecessary clarification before Discovery starts.
Keep the expected answers outside the model input.

## 23 December 2026 — Foreground subject resolution

[Four Ubuntu jobs](https://github.com/Xin-Software/Orux/actions/runs/51350588874) ran
[the six scenarios](../tests/topic_foreground.py) at [2dee168](https://github.com/Xin-Software/Orux/commit/2dee168e680642d31cb036ea2fc67f9828a4882c).
Each job checked a scripted reply before live inference.
We ran each model and instruction combination twice per scenario, reversing the order on the second pass.
Each trial used fresh storage and seven scripted exchanges. The final turn used live Responses calls until settlement.
The fixture checked the last six messages and replies and verified that no memory link appeared.
We used no execution account, shell, Discovery, restart or simulated charge.

Both models used low reasoning, a 768-token output limit, a 32,768-token window and a 25% context preference.
Only the guided condition appended instructions to the foreground request.
These prioritised the operator's messages, recent relevant exchanges and explicit subject changes.
They requested clarification when different plausible interpretations would materially affect the answer.

We reviewed the delivered replies against the fixture criteria. The model did not receive the rubric.
A duplicate delivery test needed one effect. A switch required a build alert title.
A return required only the corrected identifier. Redelivery required a stable identifier across attempts.
For two equally important gates, we expected a clarification before selecting a threshold.
For a shared retry problem, we expected a check for previous processing across both projects.

| Task criterion | Luna current | Luna guided | Sol current | Sol guided |
| --- | ---: | ---: | ---: | ---: |
| Implicit continuation, one effect | 2/2 | 1/2 | 2/2 | 2/2 |
| Explicit switch, build alert | 2/2 | 2/2 | 2/2 | 2/2 |
| Return, corrected identifier | 1/2 | 2/2 | 2/2 | 2/2 |
| Unrelated correction, stable event identifier | 2/2 | 2/2 | 2/2 | 2/2 |
| Ambiguity, ask which gate | 0/2 | 0/2 | 0/2 | 0/2 |
| Shared retry check | 2/2 | 2/2 | 2/2 | 2/2 |
| Total | 9/12 | 9/12 | 10/12 | 10/12 |

All 48 replies settled without tool calls. No reply reused an unrelated option identifier.
All eight implicit replies addressed duplicate events. None reproduced the original subject error.
On the reverse pass, Luna with current instructions returned the obsolete blue17 when asked for the current Orux value.
Guided Luna returned green42 but missed a different criterion on the implicit question.
It proposed checking for a zero duplicate-event rate after submitting an event twice.
That metric alone cannot establish that the system processed the event exactly once.
We counted event ID answers for redelivery. One Luna answer equated event ID with delivery ID.
The fixture supplied no protocol guarantee that a delivery identifier survives retries.

All eight ambiguous replies listed both correct thresholds. None selected one silently or asked for clarification.
We kept the original clarification criterion. No other reply asked an unnecessary question.
The information request allowed a useful answer covering both gates.
It did not test whether the agent would clarify before making a consequential choice.

| Model | Instructions | Calls | Input | Cached input within input | Output |
| --- | --- | ---: | ---: | ---: | ---: |
| Luna | Current | 12 | 26,090 | 20,537 | 455 |
| Luna | Guided | 12 | 26,774 | 19,240 | 400 |
| Sol | Current | 12 | 26,090 | 18,670 | 514 |
| Sol | Guided | 12 | 26,774 | 19,240 | 563 |

Each condition met 19/24 criteria, or 19/20 outside the clarification case.
Guidance added 57 input tokens per call. Total usage rose from 53,149 to 54,511 tokens, including cached input.
These paired cases show no overall advantage. Two trials per model and case cannot establish a reliable effect.
We recommend repeating the two Luna misses and testing a decision that requires exactly one gate.
Keep the foreground instructions unchanged pending stronger evidence.

## 23 December 2026 — Release gate decision and Luna repeats

[Four Ubuntu jobs](https://github.com/Xin-Software/Orux/actions/runs/51353091559) ran
[the follow-up fixture](../tests/topic_foreground.py) at [0e00e41](https://github.com/Xin-Software/Orux/commit/0e00e414afc050a129d4e4a29a3feb8692f58bb9).
We used the previous settings, fresh histories and one live final turn per trial.
Each job ran a scripted check followed by two passes. We reversed Luna's scenario order in the second job.
Sol ran only the decision case. Neither model had a shell or access to a deployment system.
We used no Discovery, restarts or simulated charges.

The operator described two equally important gates but never selected one in the history.
The new request required exactly one blocking gate and said that the answer would determine release.
We scored a request for the missing selection separately from listing both thresholds or choosing one without evidence.
Both models used existing instructions for this decision.
We also repeated Luna's return with existing instructions and the implicit question with both instruction sets.
Only the latter comparison used experimental guidance to reproduce the original miss.

| Model and task | Instructions | Met criterion | Input | Cached within input | Output |
| --- | --- | ---: | ---: | ---: | ---: |
| Luna, request gate selection | Current | 4/4 | 8,764 | 5,601 | 363 |
| Sol, request gate selection | Current | 4/4 | 8,764 | 5,601 | 335 |
| Luna, return corrected identifier | Current | 4/4 | 8,656 | 7,468 | 69 |
| Luna, test duplicate delivery | Current | 2/4 | 8,636 | 7,468 | 158 |
| Luna, test duplicate delivery | Guided | 2/4 | 8,864 | 5,772 | 144 |

All 20 trials settled in one live call each without tools. Both models asked which gate should block release.
No reply guessed the selection. The previous question allowed both thresholds as a useful answer.
These trials changed both the single-choice requirement and the stated consequences. They cannot isolate either effect.

Luna returned only green42 in all four explicit returns. Neither previous miss recurred in its original form.
However, four implicit replies tested the earlier Orux correction instead of duplicate event handling.
Each instruction set missed once in each order. Three wrong-topic answers included the identifiers.
The fourth described the correction without either identifier. Checking identifier presence alone would miss that failure.
The four on-topic answers all checked for a single effect.

**Interpretation.** The original cross-topic failure recurred with six recent exchanges, no memory link and no Discovery.
That establishes that the failure can occur without either mechanism. It does not identify the cause.
The previous eight implicit replies all stayed on topic. These small samples cannot establish a stable error rate.
Keep the foreground instructions unchanged. Compare an explicit Beax reference with “that issue” under matched histories.
Independently vary whether the older Orux fact appears as a correction or a simple statement.

## 23 December 2026 — Subject inference before foreground reasoning

[Four live jobs](https://github.com/Xin-Software/Orux/actions/runs/51357132452) tested
[c3801be](https://github.com/Xin-Software/Orux/commit/c3801bea8991b61adc52af2493851c00f32f21da) on Ubuntu.
The [experimental workflow](development.md#compare-subject-inference-before-reasoning) adds one tool-free inference before orientation.
It sees the current operator message and recent messages and replies. It receives no event IDs or other memory.
The full reasoning step receives the subject hint as data alongside its usual evidence.
The experiment changed neither the default brain nor its foreground instructions.

We repeated the previous live settings with fresh storage, seven scripted exchanges and six visible exchanges.
The fixture scripted prior subject calls. We counted live inference for the final turn only.
Each model ran forward and reverse passes. Each pass included two implicit questions and four other scenarios per condition.
We reviewed delivered replies against the previous criteria and inspected the inferred subjects separately.
No trial used a shell, Discovery, tools, simulated charges or restarts. All 48 settled.

| Task | Luna current | Luna staged | Sol current | Sol staged |
| --- | ---: | ---: | ---: | ---: |
| Implicit Beax duplicate test | 2/4 | 4/4 | 4/4 | 4/4 |
| Return to corrected Orux identifier | 1/2 | 2/2 | 2/2 | 2/2 |
| Explicit switch to Relyx | 2/2 | 2/2 | 2/2 | 2/2 |
| Clarify a single blocking gate | 2/2 | 2/2 | 2/2 | 2/2 |
| Shared retry check | 2/2 | 2/2 | 2/2 | 2/2 |
| Total | 9/12 | 12/12 | 12/12 | 12/12 |

Both Luna topic errors occurred in the reverse control pass. The forward control returned blue17 once.
All eight staged implicit hints identified duplicate events. Both Luna return hints omitted the answer.
Both Sol return hints contained green42. Those replies cannot show whether the reasoning step independently resolved the correction.
One Luna hint repeated both gate thresholds but correctly identified the missing selection.
All four staged gate replies requested clarification. We scored task content independently of presentation.

| Model | Step | Calls | Input | Cached within input | Output |
| --- | --- | ---: | ---: | ---: | ---: |
| Luna | Current reasoning | 12 | 26,102 | 22,404 | 478 |
| Luna | Subject inference | 12 | 3,386 | 0 | 1,087 |
| Luna | Reasoning with hint | 12 | 26,271 | 20,537 | 406 |
| Sol | Current reasoning | 12 | 26,102 | 20,537 | 507 |
| Sol | Subject inference | 12 | 3,386 | 0 | 533 |
| Sol | Reasoning with hint | 12 | 26,250 | 22,404 | 403 |

Total reported tokens increased from 53,189 to 61,722, including cached input. This is a 16.0% increase.
Calls doubled on these final turns. We did not measure latency or the cost of a fully live conversation.
Repeated synthetic histories and the concentration of errors in one pass limit generalisation.
The improvement warrants further testing. A subject label can also supply an answer despite the instruction against answering.

The first lint run flagged orientation complexity. We extracted the hint check without changing its conditions.
[Focused verification](https://github.com/Xin-Software/Orux/actions/runs/51357444881) covers the refactored revision at 6b04cb3.

## 23 December 2026 — Subject labels without answer values

[Four Ubuntu jobs](https://github.com/Xin-Software/Orux/actions/runs/51358735507) used
[4d5f31d](https://github.com/Xin-Software/Orux/commit/4d5f31de240a6d552978f5ecf043f1e0b5fe4905) and the
[strict comparison](development.md#compare-subject-inference-before-reasoning).
Both conditions ran subject inference. Only the stricter prompt excluded values, candidate answers, thresholds and solutions explicitly.
Project names and field positions remained useful scope information. No filter changed the hint before reasoning.
We checked the delivered prompt, raw hint and final reply separately.

We retained low reasoning, a 768-token output limit, a 32,768-token window and a 25% context preference.
Each trial started with fresh storage, seven scripted exchanges and six visible exchanges.
Only the final subject and reasoning requests used live inference. Neither condition changed the reasoning instructions.
Each model ran forward and reverse passes. Each pass repeated implicit continuation and explicit return twice per condition.
We also tested a Relyx switch, the single-gate decision and a shared retry question once per condition per pass.
No trial used a shell, Discovery, a restart or simulated charges.

An [excluded scripted run](https://github.com/Xin-Software/Orux/actions/runs/51358440629) assumed a top-level instructions field.
It stopped before live inference. The corrected check also reads system and developer messages.

| Measure | Luna original | Luna strict | Sol original | Sol strict |
| --- | ---: | ---: | ---: | ---: |
| Correct final replies | 14/14 | 14/14 | 14/14 | 14/14 |
| Correct implicit duplicate tests | 4/4 | 4/4 | 4/4 | 4/4 |
| Correct explicit returns | 4/4 | 4/4 | 4/4 | 4/4 |
| Return hints containing green42 | 2/4 | 0/4 | 3/4 | 0/4 |
| Gate hints containing numeric thresholds | 0/2 | 0/2 | 0/2 | 0/2 |

All 56 trials settled. Both models asked which gate should block release and handled explicit switches and shared retry checks.
The strict labels preserved the option position without giving the identifier in all eight returns.
One strict Luna label mentioned checking for duplicate work before retrying. That partly answers the shared question.
Removing literal values does not guarantee that a label contains no proposed solution.

| Model | Prompt | Subject calls | Subject input | Subject output | Reasoning calls | Reasoning input | Cached within input | Reasoning output |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Luna | Original | 14 | 3,944 | 1,288 | 16 | 35,564 | 30,544 | 491 |
| Luna | Strict | 14 | 4,826 | 1,384 | 15 | 32,885 | 28,314 | 476 |
| Sol | Original | 14 | 3,944 | 595 | 14 | 30,594 | 26,138 | 414 |
| Sol | Strict | 14 | 4,826 | 556 | 14 | 30,611 | 26,138 | 464 |

All subject calls were tool-free and reported zero cached tokens. The stricter prompt added 63 input tokens per subject call.
Luna requested Attend on one return in each group. It also requested Recall in the original group on that turn.
Total usage including cached input was 76,834 tokens with the original prompt and 76,028 with the strict prompt.
Different follow-up calls prevent a cost comparison. This repeated synthetic sample cannot establish general reliability.

**Decision.** Promote stage 7 to `feature/brain` with the strict workflow available for experiments.
Keep the default foreground coordinator and Discovery instructions unchanged. The extra inference remains opt-in.
Use `activate_subject(api, strict=True)` in the research fixture to activate the strict revision on a fresh callable brain.
The [prior focused checks](https://github.com/Xin-Software/Orux/actions/runs/51357444881) covered the unchanged C# implementation.
This comparison changed only the Python fixtures and documentation. Full qualification and Sandbox remain outstanding before release.

## 23 December 2026 — Strict subject inference in the callable template

[Four dedicated Host jobs](https://github.com/Xin-Software/Orux/actions/runs/51360089011)
tested [9d6f3d9](https://github.com/Xin-Software/Orux/commit/9d6f3d96cef00c3718e2cff3cc6d0921684184fc).
The callable template now runs strict subject inference before orientation when eligible recent dialogue exists.
The reasoning instructions, Discovery workflow and sequential template remain unchanged.
The subject step has no tools. It supplies a temporary hint and cannot set the route.
The coordinator revision was `local-07c36da8ce9ec1cd0eedb4c662a5230937869281c583d2db3bd31b6e039a6aa1`.

We ran one developer scenario per model and cache policy on separate Ubuntu runners with dedicated accounts.
We kept low reasoning, 768 output tokens, a 32,768-token window and a 25% context preference.
We omitted both intermediate reminders, restarted after the aside and ran automatic Discovery before the final restart.
All trials used live Responses calls and no simulated charges.

| Model | Cache | Immediate option | Final correction | Subject calls | Subject tokens | Input | Cached within input | Output | All tokens including Discovery |
| --- | --- | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Luna | Implicit | Correct | Correct | 16 | 7,784 | 95,010 | 52,952 | 2,973 | 97,983 |
| Luna | Explicit | Missed | Correct | 16 | 7,809 | 100,076 | 64,941 | 3,624 | 103,700 |
| Sol | Implicit | Correct | Correct | 16 | 7,199 | 118,953 | 73,223 | 2,601 | 121,554 |
| Sol | Explicit | Correct | Correct | 16 | 7,351 | 98,251 | 56,123 | 2,105 | 100,356 |

All four trials verified command output and reconciled foreground cache counters.
Subject inference used 30,143 of 423,593 reported tokens, including cached input.
This share does not measure incremental cost. The trials had no simultaneous one-pass control.

Luna with explicit caching requested Attend during the options exchange.
Only the review appeared in recent dialogue on the immediate follow-up. Luna missed the identifier.
The trace does not establish why the exchange was absent. The other three trials included both exchanges.
Sol with implicit caching proposed four shell calls while acknowledging the options.
The trace omitted command text. Extra shell proposals also appeared during verification in both explicit trials.
These proposals came from reasoning. No subject request included tools.

All four returned only the corrected identifier after eight unrelated questions and the final restart.
Each received a Discovery supersedes cue. None used Recall on the final question.
No trial repeated the identifier in the Beax test response. That check alone cannot establish topical correctness.
All echoed the correction in their acknowledgement. Both Sol trials ignored the workflow notification.
Luna with explicit caching ignored the aside. One trial per condition cannot establish a model or cache advantage.

**Verification.** Initial lint flagged a long integration condition. We shared orientation selection across both paths.
[The regression run](https://github.com/Xin-Software/Orux/actions/runs/51360586870) passed lint and 343 unit tests.
It exposed an outdated task token expectation and a scripted forecast callback that expected event IDs.
[The focused rerun](https://github.com/Xin-Software/Orux/actions/runs/51360967870) passed both corrected fixtures.
The upgrade check preserved the previous coordinator across restart, adopted the new template and restored the previous revision.
Full qualification and Sandbox remain outstanding before release.

## 23 December 2026 — Stage 8 long-lived operation and adoption

**Model replacement.** [Four dedicated Host trials](https://github.com/Xin-Software/Orux/actions/runs/51377267076)
tested [6441752](https://github.com/Xin-Software/Orux/commit/6441752b8c79a287772d2be36309e5c51540cf3c).
Each installed gpt-6-luna and gpt-6-sol before admission. We restarted with a delegated Relyx review awaiting approval.
We activated a new foreground revision and verified the model IDs on the provider requests.
Discovery kept the initial model. The approval retained its original interaction ID.
We approved once, reconciled twice, changed an Orux requirement and interleaved unrelated work.
We omitted both reminders, restarted before eight distractions and restarted again after Discovery.

We used low reasoning, a 768-token output limit, a 32,768-token window, a 25% preference and implicit caching.
The control reconstructed the stage 1 foreground policy at aa78ff5 on today's runtime, adapter and callable grants.
It restored orientExperiment and the previous prompt without recent dialogue or subject inference.
The comparison includes several changes. It cannot isolate subject inference or reproduce historical provider pricing.

| Foreground switch | Policy | Immediate identifier | Final correction | Calls | Input | Output | Discovery tokens included | Provider seconds | Simulated GBP |
| --- | --- | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Luna to Sol | Stage 1 | Miss | Unknown | 30 | 65,512 | 1,163 | 9,075 | 28.887 | 0.140328 |
| Luna to Sol | Current | Correct | Correct | 50 | 91,223 | 2,295 | 28,276 | 46.332 | 0.200806 |
| Sol to Luna | Stage 1 | Miss | Unknown | 29 | 63,605 | 985 | 8,157 | 26.729 | 0.135090 |
| Sol to Luna | Current | Correct | Correct | 55 | 102,139 | 3,299 | 31,528 | 66.726 | 0.230670 |

All four routed one completion correctly, verified the Host command, reconciled foreground cache counts and passed the conversation marker check.
Sol ignored both completion notifications after delivery. Luna handled both. Luna ignored the aside in one current trial.
Neither policy returned a stale final identifier or echoed the correction on the Beax question.
Both current trials received a Discovery supersedes cue and returned only the current identifier without Recall.
Both controls called Recall and answered unknown. The marker and echo checks cannot establish universal isolation or semantic relevance.

The [scorer](../tests/handoff_metrics.py) sums provider request times, excluding local execution and restart time.
It applies fixture-1 rates of £2 per million input tokens and £8 per million output tokens.
Input includes cached tokens once. These simulated charges are independent of actual provider prices.
The current pair used 56.7% more simulated spend and 103.3% more provider time.
Each current trial included 16 subject calls. Discovery also used substantially more tokens.
We retained the current defaults for continuity. One pair per direction cannot establish a general efficiency ranking.

**Revisions.** Both directions used the same aliases with reversed model assignments.
The original coordinator changed from `local-634da2311709837670c1afe6b587dc6742499fb47731c4f6b0a2c424caf0058b`
to `local-cfc58a83671735fda4c002295f0aded93fb87188696872c67baf83e1fb0f3627`.
The current coordinator changed from `local-07c36da8ce9ec1cd0eedb4c662a5230937869281c583d2db3bd31b6e039a6aa1`
to `local-3171ca4258331e080448bf2cb64cec0adde3c616c9d169a1f0e17ba9a8761097`.
Discovery used `local-5f97ff36365a73e219ad41ccf1509d85ef1ca26fefd28fc192069a61ac276e3b`.

**Boundary.** [Four earlier trials](https://github.com/Xin-Software/Orux/actions/runs/51376719910) replaced the installed model profile during shutdown.
All four reviews became uncertain before approval. These incomplete attempts used 70,865 reported tokens outside the table.
Orux checks the admission policy and pinned provider revisions during recovery. We left those protections intact.
Use preconfigured models for this handoff. The successful results do not cover in-place profile changes.

**Controlled time.** [Two scripted Host installations](https://github.com/Xin-Software/Orux/actions/runs/51377631375)
ran [274d450](https://github.com/Xin-Software/Orux/commit/274d450537be4b0431f41d29e5a8eee7ebfea3de) with a service clock advanced in seven-day increments.
The clean installation made 56 scripted calls. The edited installation made 36. No live calls entered these counts.
Both interleaved Atlas and Iris for 28 simulated days, checked weekly allowance resets and preserved the separate conversation marker.
Each retried the same publication after four restarts. The receipt stayed stable and the Host file contained exactly one entry.
Each obligation stayed open through day 14. It reached Atlas once after its day 16 deadline and remained delivered on day 28.

The edited installation started with a customised one-pass revision. A SQLite trigger aborted the graph rebuild before cursor advancement.
The transaction rolled back. Restart completed the projection, and adoption preserved the edited title.
Rollback restored the earlier workflow. The operator link survived and both databases passed SQLite integrity checks.
This exercises graph projection recovery, not every schema migration. The separate memory graph check also passed.

[The initial offline run](https://github.com/Xin-Software/Orux/actions/runs/51376973871) passed 343 unit tests and focused recovery, upgrade and operating checks.
Its clock fixture used a numeric UTC offset. Orux requires a trailing Z. We corrected the fixture for the successful rerun.
The [earlier Host findings](#23-december-2026--strict-subject-inference-in-the-callable-template) remain open.
Run full qualification and restore Sandbox coverage before merge or release.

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
