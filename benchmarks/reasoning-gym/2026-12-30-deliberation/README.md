# Prediction and independent checks on Host

[Benchmark index](../../README.md) · [Automatic output controls](../2026-12-30-automatic/README.md) · [Earlier predictions](../2026-12-30-awareness/README.md)

Keep the default brain. Test provisional choices on consequential operational tasks before adding a routing policy.
Luna improved on operational choices. Sol already solved every control case. Neither model reliably improved on general reasoning.

## Conditions

All four variants use the same guided foreground agent with optional Decide.
Private preparatory calls use the same model, the current question and no tools.
They have no prior conversation, reference answer or evaluator feedback.

| Stage | Arm | Evidence available to the foreground |
|---|---|---|
| 2.9a | preliminary | Working notes with instructions to omit a final answer and confidence |
| 2.9b | hidden | A provisional answer without its numeric confidence |
| 2.9c | visible | The same answer and its stated probability of correctness |
| 2.9d | challenge | The same visible forecast plus a separate verification that did not see the forecast |

The harness shares one prediction across the last three arms per question. It parses a JSON string answer and integer confidence.
If parsing fails, those arms receive a missing-forecast notice. Challenge still receives its independent check.
The foreground sessions remain separate. The relay adds evidence only to the current model input.
The harness does not change persistent Predict records or the default workflow.

## Operational decisions

[Luna log](operational-luna.log) · [Sol log](operational-sol.log) · [New families](../../../tests/benchmarks/expanded_choices.py)

| Model | Arm | Original /48 | New /48 | Total /96 | Infeasible | Decide calls | Tokens | Seconds |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| luna | persistent | 38 | 40 | 78 | 1 | 0 | 227,845 | 3.01 |
| luna | guided-persistent | 39 | 40 | 79 | 0 | 9 | 269,861 | 3.23 |
| luna | preliminary | 42 | 41 | 83 | 2 | 2 | 296,889 | 5.17 |
| luna | hidden | 47 | 44 | 91 | 0 | 2 | 299,485 | 5.19 |
| luna | visible | 45 | 46 | 91 | 1 | 1 | 297,790 | 5.12 |
| luna | challenge | 45 | 41 | 86 | 1 | 0 | 338,438 | 7.23 |
| sol | persistent | 48 | 48 | 96 | 0 | 0 | 217,688 | 2.45 |
| sol | guided-persistent | 48 | 46 | 94 | 0 | 0 | 233,765 | 2.59 |
| sol | preliminary | 47 | 48 | 95 | 0 | 0 | 265,772 | 4.34 |
| sol | hidden | 48 | 48 | 96 | 0 | 0 | 266,425 | 3.99 |
| sol | visible | 47 | 48 | 95 | 0 | 0 | 266,590 | 3.92 |
| sol | challenge | 48 | 48 | 96 | 0 | 0 | 295,509 | 5.38 |

The persistent control is the default brain. Guided-persistent adds optional Decide and guidance without preliminary inference.
Each model and arm received the same 48 two-turn conversations. The suite scores choices against feasible expected costs.
The new half covers correlated failover, capacity risk limits, migration testing and conditional inspection.
The optimal action changed on 15 of the 24 new revisions. The harness did not execute external actions.

Luna scored 91/96 with either forecast display. Showing confidence gained four correct decisions and lost four.
The independent check gained two and lost seven compared with visible confidence.
Hidden forecasts gained ten and lost two against working notes.
Compared with the default, hidden forecasts improved 15 conversations and worsened five.
Visible forecasts improved 14 conversations and worsened two.
Exploratory two-sided sign tests on conversation totals gave p = 0.0414 and 0.0042 respectively.
These tests do not adjust for multiple comparisons or repeated templates. A single run cannot establish generalisation.

## Reasoning Gym

[Full Luna](full-luna.log) · [Full Sol](full-sol.log) · [Quick Luna](quick-luna.log) · [Quick Sol](quick-sol.log)

Managed Agent is the model reference. Fresh is the default brain reference.
Gains, losses and exact two-sided McNemar tests compare full credit with fresh. Mean reward includes partial credit.
All question and reference hashes matched both saved controls. The controls ran earlier.
Neither model invoked a cognitive tool in the new Gym trials.

### Full

| Model | Arm | Full credit | Mean reward | Gained | Lost | Paired p | Tokens | Seconds |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| luna | managed | 174/200 | 0.8726 | 27 | 8 | 0.00188 | 124,685 | 3.23 |
| luna | fresh | 155/200 | 0.7790 | — | — | — | 446,402 | 2.95 |
| luna | preliminary | 147/200 | 0.7480 | 19 | 27 | 0.302 | 613,319 | 5.93 |
| luna | hidden | 157/200 | 0.7943 | 23 | 21 | 0.8804 | 607,111 | 5.65 |
| luna | visible | 156/200 | 0.7837 | 22 | 21 | 1 | 613,873 | 5.79 |
| luna | challenge | 161/200 | 0.8058 | 24 | 18 | 0.4408 | 739,146 | 8.35 |
| sol | managed | 185/200 | 0.9252 | 8 | 8 | 1 | 91,509 | 2.49 |
| sol | fresh | 185/200 | 0.9252 | — | — | — | 443,066 | 3.45 |
| sol | preliminary | 182/200 | 0.9101 | 6 | 9 | 0.60724 | 563,055 | 5.06 |
| sol | hidden | 178/200 | 0.8902 | 4 | 11 | 0.11847 | 558,918 | 4.82 |
| sol | visible | 182/200 | 0.9101 | 7 | 10 | 0.62906 | 561,610 | 4.92 |
| sol | challenge | 184/200 | 0.9201 | 6 | 7 | 1 | 669,151 | 7.24 |

### Quick

| Model | Arm | Full credit | Mean reward | Gained | Lost | Paired p | Tokens | Seconds |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| luna | managed | 22/24 | 0.9167 | 7 | 0 | 0.01563 | 14,846 | 3.87 |
| luna | fresh | 15/24 | 0.6525 | — | — | — | 53,893 | 2.98 |
| luna | preliminary | 20/24 | 0.8337 | 6 | 1 | 0.125 | 73,024 | 6.03 |
| luna | hidden | 18/24 | 0.8145 | 6 | 3 | 0.50781 | 73,104 | 6.02 |
| luna | visible | 18/24 | 0.8149 | 6 | 3 | 0.50781 | 72,458 | 5.77 |
| luna | challenge | 20/24 | 0.8703 | 6 | 1 | 0.125 | 88,592 | 8.58 |
| sol | managed | 20/24 | 0.8337 | 1 | 2 | 1 | 10,636 | 2.81 |
| sol | fresh | 21/24 | 0.8750 | — | — | — | 52,450 | 3.45 |
| sol | preliminary | 20/24 | 0.8333 | 0 | 1 | 1 | 66,177 | 4.9 |
| sol | hidden | 21/24 | 0.8750 | 0 | 0 | 1 | 66,286 | 4.81 |
| sol | visible | 20/24 | 0.8333 | 0 | 1 | 1 | 66,489 | 4.99 |
| sol | challenge | 21/24 | 0.8750 | 0 | 0 | 1 | 80,361 | 7.52 |

## Forecast quality

Each shared forecast counts once. The Brier score uses the probability that the provisional answer earns full credit.
Lower scores indicate better probability estimates. Invalid forecasts remain in all final accuracy calculations.

| Task | Model | Valid | Initially correct | Mean confidence | Brier | Final correct with hidden confidence on valid trials |
|---|---|---:|---:|---:|---:|---:|
| Operational | Luna | 84/96 | 75 | 99.44% | 0.1067 | 79 |
| Operational | Sol | 96/96 | 91 | 99.67% | 0.0515 | 96 |
| Full Gym | Luna | 126/200 | 103 | 92.56% | 0.1068 | 100 |
| Full Gym | Sol | 200/200 | 183 | 95.70% | 0.0614 | 178 |

All 14 incorrect valid operational forecasts carried 99% or 100% confidence.
A low-confidence trigger would miss those errors. Validate the forecast format before interpreting Luna's Gym results.
The logs do not include raw outputs. They cannot identify the format defect.

## Protocol and recovery

[Main run](https://github.com/Xin-Software/Orux/actions/runs/52860198042) tested [a77604d](https://github.com/Xin-Software/Orux/commit/a77604d6d00702e2089c54076d7302ecdba2fcf9).
The Luna shortest-path job stopped at full index 10. It retained all completed groups.
[First recovery](https://github.com/Xin-Software/Orux/actions/runs/52862325729) completed indices 15–24 and stopped again at index 10.
[Second recovery](https://github.com/Xin-Software/Orux/actions/runs/52863036344) completed indices 10–14 with extra terminal-state diagnostics.
All returned handled answers. We cannot establish why the earlier attempts stopped.
The record includes each completed slot once. It excludes incomplete attempts and their unreported costs.

The 2,944 recorded trials used 5,480 reported calls and 8,070,003 tokens after counting shared work once.
Tables charge each arm its full standalone tokens and mean seconds, including the shared prediction where used.
Timing excludes installation. No scored trial reported an output limit or blank answer.
Both gpt-6-luna and gpt-6-sol used the Responses API with automatic output length and low effort.
Reasoning Gym 0.1.25 used Python 3.12 and PYTHONHASHSEED=0. Quick used seed 454. Full used 1454.
We ran one attempt per scored slot. The qualification profile did not run.
The logs exclude questions, replies and tool arguments.

Run this from the repository root with the benchmark dependencies to compare against the model reference.

```bash
python3 tests/benchmarks/report.py benchmarks/reasoning-gym/2026-12-30-automatic/full.log \
  benchmarks/reasoning-gym/2026-12-30-deliberation/full-*.log \
  --profile full --arms managed fresh preliminary hidden visible challenge --reference managed
```
