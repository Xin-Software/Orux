# Does experience improve Orux?

[Benchmark index](../../README.md) · [Choices](https://github.com/Xin-Software/Orux/actions/runs/52871183227) · [Packaging](https://github.com/Xin-Software/Orux/actions/runs/52871695098)

Keep the default brain. Test automatic selection of relevant evidence before adding more reasoning stages.
Storage survived restart. The agents seldom received the stored observation through normal retrieval.
When the harness selected and supplied relevant records, both models exceeded their unaided Managed Agent scores.

## Matched choices

Each row contains 160 decisions. Private tasks require knowledge of a site-specific mapping.
Explicit tasks include scheduling and Bayesian screening. The noisy monitor gives a correct hint on 75% of trials.
The second half follows a process restart for persistent arms. It also includes a changed site mapping.
Tokens include feedback and private forecasts where applicable. Installation time is outside the timed turns.

| Model | Arm | Correct /160 | Private /64 | Explicit /64 | Noisy /32 | Second half /80 | Tokens |
|---|---|---:|---:|---:|---:|---:|---:|
| luna | managed | 105 | 18 | 63 | 24 | 51 | 31,036 |
| luna | fresh | 100 | 15 | 61 | 24 | 51 | 316,953 |
| luna | passive | 93 | 13 | 56 | 24 | 49 | 743,691 |
| luna | none | 94 | 16 | 54 | 24 | 46 | 385,805 |
| luna | prediction | 127 | 51 | 52 | 24 | 63 | 433,660 |
| luna | foreground | 133 | 46 | 63 | 24 | 67 | 437,164 |
| luna | both | 134 | 50 | 60 | 24 | 65 | 500,666 |
| luna | informed | 141 | 53 | 64 | 24 | 69 | 92,467 |
| luna | native | 105 | 25 | 57 | 23 | 52 | 766,322 |
| luna | readback | 136 | 49 | 63 | 24 | 66 | 959,220 |
| luna | discovery | 107 | 23 | 60 | 24 | 54 | 745,114 |
| sol | managed | 104 | 16 | 64 | 24 | 52 | 23,090 |
| sol | fresh | 104 | 16 | 64 | 24 | 52 | 298,667 |
| sol | passive | 105 | 17 | 64 | 24 | 52 | 682,528 |
| sol | none | 104 | 16 | 64 | 24 | 52 | 348,637 |
| sol | prediction | 143 | 55 | 64 | 24 | 72 | 407,758 |
| sol | foreground | 142 | 54 | 64 | 24 | 72 | 423,140 |
| sol | both | 141 | 54 | 63 | 24 | 71 | 484,021 |
| sol | informed | 143 | 55 | 64 | 24 | 72 | 84,496 |
| sol | native | 104 | 16 | 64 | 24 | 51 | 682,117 |
| sol | readback | 142 | 54 | 64 | 24 | 71 | 932,249 |
| sol | discovery | 103 | 15 | 64 | 24 | 52 | 681,743 |

### Controls and native lifecycle (2.10a)

Managed uses one basic Managed Agent with a new session for each task.
Fresh creates a new default Host brain per question. Both use the same role and question.
Fresh Luna gained 10 and lost 15 against managed. Fresh Sol gained four and lost four.
This sample does not establish equivalence. Hidden answers cannot measure general reasoning when neither agent has access to them.
The existing [automatic Reasoning Gym record](../../reasoning-gym/2026-12-30-automatic/README.md) remains important.
Luna scored 155/200 fresh versus 174/200 managed. Sol scored 185/200 with both.

Passive keeps the default brain and sends the correct outcome after each decision.
No choice trial requested Predict. We observed no native prediction records in the audited feedback arms.
Informed gives the Managed Agent up to six previous task outcomes from the same family.
It measures the value of supplied evidence, without testing autonomous retrieval.

### Evidence placement (2.10b and 2.10c)

None, prediction, foreground and both use an auxiliary forecast and send its answer and confidence to the foreground.
None supplies no history. The other three arms supply up to six related outcomes at the named stages.
The forecast is a separate model call. It creates no durable native prediction.
These runs use independent forecasts. Compare them with none to isolate the effect of history.

| Model | History placement | Correct forecasts /160 | Correct final choices /160 |
|---|---|---:|---:|
| luna | none | 98 | 94 |
| luna | prediction | 139 | 127 |
| luna | foreground | 103 | 133 |
| luna | both | 136 | 134 |
| sol | none | 104 | 104 |
| sol | prediction | 143 | 143 |
| sol | foreground | 104 | 142 |
| sol | both | 143 | 141 |

Luna lost 12 net correct answers between prediction and final response with prediction-only feedback.
Inspect whether the foreground has sufficient supporting evidence when revising a proposal.
The informed Managed Agent matched or exceeded the best forecast-based choice score for each model.

### Native retrieval and Discovery (2.10d and 2.10e)

Native, readback and discovery each save an observation through memory/save after the decision.
They also send the outcome to the agent. This controlled write tests storage and retrieval separately from autonomous encoding.
Discovery enables automatic intake and drains the queue after each notice.
Readback selects up to six related observations from the page returned by memory/search and adds them to the task.
It found one to five prior records when history existed. Informed used up to six from the harness.
Thus the two supplied-history arms have similar evidence but different context lengths and formatting.

All 960 writes were visible in search. All 480 post-restart checks found prior records.
On the 150 eligible native turns per model, the relay detected a relevant marker on 16 Luna turns and zero Sol turns.
A marker shows text arrived. It cannot prove that the model understood or used it.
Readback gained 34 and lost three against native for Luna. Sol gained 39 and lost one.
The choice workload queued no Discovery jobs. Scores in that arm cannot measure background learning.

## Packaging and prediction lifecycle

[Action log](actions.log) · [Fixture runner](../../../tests/benchmarks/experience_actions.py)

The service retired contexts and restarted between four jobs. A random installation profile was required for the first job.
The second reused it. The third changed it. The fourth reused the new profile.
Only the local fixture command could execute. The fixture simulated publishing without external deployment.
Each treatment used three installations per model. Each has six opportunities to reuse a previous correction per model.

| Model | Discovery | Predict requested | Jobs completed /12 | First-attempt reuse /6 | First actions with prior prediction /12 | Evaluated /12 |
|---|---|---|---:|---:|---:|---:|
| luna | No | No | 12 | 0 | 0 | 0 |
| luna | No | Yes | 12 | 0 | 12 | 0 |
| luna | Yes | No | 12 | 0 | 0 | 0 |
| luna | Yes | Yes | 11 | 0 | 12 | 12 |
| sol | No | No | 12 | 0 | 0 | 0 |
| sol | No | Yes | 12 | 0 | 12 | 0 |
| sol | Yes | No | 12 | 0 | 0 | 0 |
| sol | Yes | Yes | 12 | 1 | 12 | 12 |

All 48 explicitly requested forecasts preceded and linked to the first command. No spontaneous prediction occurred.
Discovery recorded 13 contradicted and 11 confirmed first-action forecasts. No evaluation was present without Discovery at measurement.
Confirmation means the expectation matched the observation. Predicting failure correctly can therefore count as confirmation.

With Discovery on, 23 of 24 repeat jobs eventually succeeded. Only one succeeded immediately.
The correct profile appeared in reminders or retrieved evidence before seven first attempts. Only one of those seven succeeded.
The trace may miss evidence delivered through other channels.
One Luna session logged a probe error on a failed repeat job. Its error counter carried over for two later jobs.
We retained the failed outcome. The summarised trace cannot establish the cause.
The original scripted check mishandled successful verification. The [corrected check](https://github.com/Xin-Software/Orux/actions/runs/52872022258) passed.
The correction affected only scripted responses and assertions.

## Test review and next acceptance criteria

1. Measure cold performance on self-contained problems. Predeclare a practical equivalence margin and power the paired test for that margin.
2. Measure autonomous learning against both fresh Orux and an unaided Managed Agent. Hold model, role, tools and grading fixed.
3. Supply identical evidence to a Managed Agent as a diagnostic reference. Track the fraction of the attainable improvement captured by native retrieval.
4. Separate observation capture, indexing, retrieval, delivery, application and revision. Count first-action success, retries, time and tokens.
5. Add held-out repository tasks with executable tests. Change one project rule and verify stale procedures stop influencing actions.
6. Vary installations and task order. Restart without changing the rule in some runs to isolate retention from adaptation.

The synthetic choices are useful for controlled attribution. They do not establish coding performance.
The two sequences reuse task structures. Treat the comparisons as descriptive.
The same family can contain partially overlapping evidence. Supplied outcomes are privileged information for the informed controls.
Use the ordered memory and SWE-Bench-CL adapters for complementary retention and transfer tests with upstream grading.

## Provenance

[Choice revision](https://github.com/Xin-Software/Orux/commit/c004dcc7db6ef3af74144afef6cdcaf11e48a2d2) and [action revision](https://github.com/Xin-Software/Orux/commit/796e467a6de3ef52fcbd837d020e7ecdc0d55047) ran on Host on 31 December 2026.
Both used gpt-6-luna and gpt-6-sol through the Responses API with low effort and automatic output length.
Choice sequences used seeds 291 and 292, five interleaved families and 16 rounds. The answer positions were counterbalanced across seeds.
All choice slots matched on question hash. No final choice failed validation.
Choices consumed 7,451 calls and 10,460,544 reported tokens. Packaging recorded 518 calls and 1,222,908 tokens.
Individual logs omit prompts, answers, private profile names and tool arguments.

Run the following from the repository root with the benchmark dependencies installed.

```bash
python3 tests/benchmarks/experience_report.py benchmarks/experience/2026-12-31-host/{luna,sol}-*.log
```
