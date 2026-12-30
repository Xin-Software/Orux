# Cognitive workflows and provisional forecasts on Host

[Benchmark index](../../README.md) · [Automatic output baselines](../2026-12-30-automatic/README.md) · [Full](full.log) · [Quick](quick.log) · [Operational](operational.log)

Keep the default brain. Test the extra inference separately from the confidence signal before changing decision policy.

## Reasoning Gym

The Managed Agent provides the model reference. The fresh brain provides the architecture reference.
The aware arm explicitly permits internal workflows. The guided arm also suggests when to use them.
Both offer callable Decide. Neither model requested any internal function in 896 new Gym trials.
All question and reference hashes matched the saved automatic controls. Gains, losses and exact McNemar tests use fresh.
Full credit means a reward of one. The mean includes partial credit.

### Full

| Model | Arm | Solved | Accuracy | Mean reward | Gained | Lost | Paired p | Tokens | Mean seconds |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|
| luna | managed | 174/200 | 87.0% | 0.8726 | 27 | 8 | 0.0019 | 124,685 | 3.23 |
| luna | fresh | 155/200 | 77.5% | 0.7790 | — | — | — | 446,402 | 2.95 |
| luna | aware | 154/200 | 77.0% | 0.7846 | 26 | 27 | 1 | 463,405 | 3 |
| luna | guided | 142/200 | 71.0% | 0.7279 | 22 | 35 | 0.1112 | 471,420 | 3.01 |
| sol | managed | 185/200 | 92.5% | 0.9252 | 8 | 8 | 1 | 91,509 | 2.49 |
| sol | fresh | 185/200 | 92.5% | 0.9252 | — | — | — | 443,066 | 3.45 |
| sol | aware | 176/200 | 88.0% | 0.8803 | 6 | 15 | 0.0784 | 457,817 | 3.49 |
| sol | guided | 177/200 | 88.5% | 0.8851 | 6 | 14 | 0.1153 | 466,489 | 3.36 |

Against the Managed Agent, Luna gained nine and lost 29 with permission alone.
Guidance gained seven and lost 39. Sol gained seven and lost 16 or 15 respectively.
The controls ran earlier. Treat comparisons as exploratory because run variation and related questions can affect results.

### Quick

| Model | Arm | Solved | Accuracy | Mean reward | Gained | Lost | Paired p | Tokens | Mean seconds |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|
| luna | managed | 22/24 | 91.7% | 0.9167 | 7 | 0 | 0.0156 | 14,846 | 3.87 |
| luna | fresh | 15/24 | 62.5% | 0.6525 | — | — | — | 53,893 | 2.98 |
| luna | aware | 20/24 | 83.3% | 0.8666 | 6 | 1 | 0.125 | 55,462 | 3.45 |
| luna | guided | 16/24 | 66.7% | 0.6675 | 3 | 2 | 1 | 57,129 | 3.33 |
| sol | managed | 20/24 | 83.3% | 0.8337 | 1 | 2 | 1 | 10,636 | 2.81 |
| sol | fresh | 21/24 | 87.5% | 0.8750 | — | — | — | 52,450 | 3.45 |
| sol | aware | 20/24 | 83.3% | 0.8333 | 2 | 3 | 1 | 54,593 | 3.77 |
| sol | guided | 21/24 | 87.5% | 0.8750 | 1 | 1 | 1 | 56,853 | 3.83 |

## Operational choices

We ran all seven arms again with automatic output. Each arm received identical prompts on 24 two-turn conversations per model.
The second turn changes the evidence. Sixteen cases require changing the decision. Eight retain the optimal choice.
The harness scores simulated choices against the lowest feasible expected cost. No external action runs.

| Model | Arm | First /24 | Revised /24 | Total /48 | Tokens | Mean seconds | Adviser calls |
|---|---|---:|---:|---:|---:|---:|---:|
| luna | aware | 22 | 21 | 43 | 116724 | 2.94 | 0 |
| luna | callable | 24 | 18 | 42 | 114087 | 3.03 | 0 |
| luna | decide | 22 | 20 | 42 | 155803 | 5.02 | 48 |
| luna | forecast | 24 | 23 | 47 | 203854 | 6.19 | 15 |
| luna | guided | 21 | 21 | 42 | 139816 | 3.1 | 7 |
| luna | persistent | 21 | 19 | 40 | 112135 | 2.79 | 0 |
| luna | selective | 22 | 21 | 43 | 180935 | 6 | 48 |
| sol | aware | 24 | 24 | 48 | 111612 | 2.57 | 0 |
| sol | callable | 24 | 24 | 48 | 109379 | 2.34 | 0 |
| sol | decide | 24 | 23 | 47 | 142904 | 3.7 | 48 |
| sol | forecast | 24 | 24 | 48 | 148427 | 4.49 | 0 |
| sol | guided | 23 | 24 | 47 | 115222 | 2.52 | 0 |
| sol | persistent | 24 | 24 | 48 | 107175 | 2.48 | 0 |
| sol | selective | 24 | 24 | 48 | 170611 | 5.24 | 48 |

Persistent is the default control. Decide always requests advice. Selective first uses a routing inference.
Callable offers Decide without guidance. Forecast adds an independent preliminary choice to guided before the foreground response.
Luna improved in eight conversations and declined in one with forecast versus persistent.
The exploratory two-sided sign test gives p = 0.039 before multiple comparisons.
Four templates and one run cannot establish generalisation. Sol had no room to improve.

## Prediction and confidence

The default brain reserves Predict for testable experiments. Discovery can assess an observed outcome later.
It does not require a forecast of every answer. No model voluntarily used Predict here.
Our experimental estimate uses a tool-free inference after orientation. It creates no persistent prediction.
We pass the tentative choice and its estimated probability of being optimal to the foreground agent.
The evaluator sees the answer key. No grader feedback reaches the agent.

| Model | Valid estimates | Mean confidence | Preliminary accuracy | Brier score | Final accuracy on valid estimates |
|---|---:|---:|---:|---:|---:|
| Luna | 45/48 | 99.13% | 42/45 | 0.0654 | 44/45 |
| Sol | 46/48 | 99.80% | 45/46 | 0.0218 | 46/46 |

The harness confirmed all 91 valid estimates in foreground input. Five failed strict parsing and remain in final scores.
All three wrong Luna estimates had 99% confidence. Sol's wrong estimate had 100%.
Only one of those four errors triggered advice. The foreground corrected three, two without advice.
A threshold below 95% would trigger no review. Do not use stated confidence as the sole decision signal.
Compare forecast only, forecast with confidence hidden, and forecast with confidence visible under matched inference budgets.

## Recognition and execution

[Original probe](recognition.log) · [Independent repeat with name matching](repeat.log)

Each model received nine capability questions and one explicit Decide request for each of three configurations.
The original exact-string rule scored Luna 12/27 and Sol 0/27. The repeat checks for a unique available name in the reply.
It scored Luna 25/27 and Sol 26/27. The three misses involved Investigate.
Both models executed Decide and received advice on all 12 explicit requests across both runs.
The two runs used new responses. The repeat cannot retrospectively classify the original answers.

## Provenance

[Main run](https://github.com/Xin-Software/Orux/actions/runs/52856006015) used [31e0865](https://github.com/Xin-Software/Orux/commit/31e08659357bddff77ee709290726c6ef9756039).
[Recognition repeat](https://github.com/Xin-Software/Orux/actions/runs/52857335145) used [d582d80](https://github.com/Xin-Software/Orux/commit/d582d805b50236e639206854af19ae930faf9c95).
The 1,688 live turns consumed 2,491 calls and 4,265,867 tokens. No failed turns or output limits were recorded.
93 turns exceeded 768 output tokens on at least one call. Both models used low effort on the Responses API.
Reasoning Gym 0.1.25 used Python 3.12, PYTHONHASHSEED=0, quick seed 454 and full seed 1454.
Host installations reset between independent questions and between operational scenarios. Timing excludes installation.
No qualification profile ran. Each log records metrics without prompts, answers or tool arguments.

Run the following from the repository root to compare against both controls.

```bash
for ref in managed fresh; do
  python3 tests/benchmarks/report.py benchmarks/reasoning-gym/2026-12-30-{automatic,awareness}/full.log \
    --profile full --arms managed fresh aware guided --reference "$ref"
done
```
