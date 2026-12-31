# Continuous prediction feedback on Host

[Benchmark index](../../README.md) · [Luna](luna.log) · [Sol](sol.log) · [Workflow](https://github.com/Xin-Software/Orux/actions/runs/52866146977)

Detailed outcomes helped both models learn undocumented rules. Accuracy summaries alone could not identify the right adapter.
Confidence fell after a rule change. Across all tasks, errors did not consistently reduce the next confidence estimate.

## Results

Each row covers 160 turns. Predicted counts correct preliminary choices. Final counts correct foreground decisions.
Confidence is the mean probability assigned to the preliminary choice. Brier measures squared probability error. Lower is better.
Change measures percentage points from a wrong forecast to the next forecast in that family and sequence.
Costs represent standalone use. Time measures mean seconds excluding setup.

| Model | Arm | Predicted | Final | Confidence | Brier | Change | Tokens | Seconds |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| luna | control | 93 | 85 | 64.61% | 0.0967 | 0 | 386,025 | 2.71 |
| luna | history | 136 | 138 | 82.95% | 0.1047 | 1.83 | 518,727 | 2.62 |
| luna | summary | 99 | 96 | 64.63% | 0.1154 | 0 | 399,084 | 2.79 |
| luna | combined | 132 | 127 | 82.15% | 0.1094 | 2.11 | 531,910 | 2.74 |
| luna | calibrated | 93 | 92 | 60.45% | 0.0994 | -4.11 | 396,177 | 2.86 |
| sol | control | 96 | 96 | 64.78% | 0.0875 | 0 | 382,063 | 2.39 |
| sol | history | 141 | 141 | 86.31% | 0.0688 | 11.44 | 503,299 | 2.41 |
| sol | summary | 96 | 97 | 64.66% | 0.0875 | 0 | 382,253 | 2.52 |
| sol | combined | 142 | 142 | 84.75% | 0.0749 | 5.94 | 516,285 | 2.36 |
| sol | calibrated | 96 | 98 | 61.58% | 0.0845 | -3.46 | 428,121 | 2.9 |

The calibrated row reports adjusted probabilities. The raw predictions and probabilities are identical to control by design.
It cannot improve the original prediction. It can influence the foreground decision. The foreground makes a separate model call.
A lower Brier score alone does not establish better decisions. An incorrect low-confidence guess can incur little squared error.

## Final decisions by task

Each family contributes 32 decisions per row. The five families use different evidence.

| Model | Arm | Stable mapping | Changed mapping | Noisy monitor | Deadlines | Screening |
|---|---|---:|---:|---:|---:|---:|
| luna | control | 0 | 5 | 24 | 29 | 27 |
| luna | history | 28 | 22 | 24 | 32 | 32 |
| luna | summary | 4 | 9 | 24 | 30 | 29 |
| luna | combined | 27 | 19 | 24 | 27 | 30 |
| luna | calibrated | 2 | 8 | 24 | 30 | 28 |
| sol | control | 0 | 8 | 24 | 32 | 32 |
| sol | history | 28 | 25 | 24 | 32 | 32 |
| sol | summary | 0 | 9 | 24 | 32 | 32 |
| sol | combined | 28 | 26 | 24 | 32 | 32 |
| sol | calibrated | 3 | 7 | 24 | 32 | 32 |

The first two families require private site knowledge. Queue identity alternates. Job numbers are irrelevant.
The control has no way to infer the correct adapter beyond guessing. Both models scored zero on the stable mapping.
The two seeds repeat a small set of mappings. These outcomes are correlated and exaggerate the apparent overall advantage.
The noisy monitor has a stated 75% hit rate. All conditions achieved 24/32. Deterministic adjustment worsened the Brier score from 0.1875 to 0.2193.
The deadline and screening families supply enough information to compute the answer. Their results provide little evidence of transfer.

## Reaction to unexpected errors

In the changed mapping, both adapters change without notice after round eight.
Each history and combined session forecast both round nine and round ten incorrectly.
Round eleven revisits the same queue as round nine. These confidence means use two seeds per model.

| Model | Evidence | Round 9 | Round 10 | Round 11 | Rounds 13–16 correct forecasts |
|---|---|---:|---:|---:|---:|
| Luna | History | 90% | 85% | 55% | 8/8 |
| Luna | Combined | 82.5% | 81% | 46.5% | 8/8 |
| Sol | History | 92% | 76.5% | 75% | 8/8 |
| Sol | Combined | 87% | 73.5% | 67.5% | 8/8 |

Sol recovered on both queues in rounds 11–12 in both conditions. Luna needed more observations.
An error early in a new task can supply useful evidence and increase subsequent confidence.
The aggregate change includes those early cases. Its sign alone does not measure calibration.

## Conditions and protocol

- 2.9e control gives the forecaster only the current task.
- 2.9f history supplies up to six previous related tasks, predictions, confidence values, correctness and actual outcomes.
- 2.9g summary supplies overall and last-four counts, hits and mean confidence within each family.
- 2.9h combined supplies both sources.
- 2.9i calibrated reuses control forecasts. Each adjusted probability equals (2 × raw probability + prior hits) / (2 + prior trials), using up to eight previous family trials.

[Revision ee577c3](https://github.com/Xin-Software/Orux/commit/ee577c3162537d6354268d4030b6aabecda97424) ran on 30–31 December 2026.
Both gpt-6-luna and gpt-6-sol used the Responses API, low effort and automatic output length on Host.
Each condition and seed used a separate persistent Host installation with guided optional Decide.
Seeds 291 and 292 each supplied 16 interleaved rounds across five families. Each task used a new conversation.
The harness supplied feedback to both the forecaster and the foreground agent. The foreground also received the provisional answer.
The harness released each simulated outcome after the final choice. It retained feedback only within the sequence.
The experiment did not train model weights or exercise durable Discovery learning. It did not execute external actions.
No agent requested Decide. Recall was the only cognitive tool used. All final answers were valid.
The run used 2,924 calls and 4,368,282 tokens after counting the shared forecasts once.
No turn failed or reached an output limit. The earlier Reasoning Gym controls use different tasks and are not comparable.

There are only two independent sequences per condition. Do not treat the 160 turns as independent experiments.
Repeat with counterbalanced mappings and more seeds before changing the default brain.
Separate forecast-only feedback from foreground-only feedback to identify which stage benefits.

## Reproduce the report

Install the benchmark dependencies. Run this from the repository root.

```bash
python3 tests/benchmarks/continuous_report.py benchmarks/continuous/2026-12-31-host/*.log
```

On the experiment branch, a push that changes the continuous runner, tests or workflow and starts with `[host-learning]` requests live execution.
