# Automatic output length on Host

[Benchmark index](../../README.md) · [Full trials](full.log) · [Quick trials](quick.log) · [Host run](https://github.com/Xin-Software/Orux/actions/runs/52854243645)

Use the Managed Agent as the model reference and the fresh brain as the architecture reference.
On 30 December 2026, all 896 trials returned nonblank answers. No response reported an output limit failure.
In 95 trials, at least one call exceeded 768 output tokens. The largest call used 2,356 output tokens.
The run used 899 reported model calls and 1,237,487 tokens.

## Full comparison

Each configuration received the same 200 questions. Accuracy counts only full credit.
The last column shows the number of questions with a call above the previous cap.

| Model | Condition | Full credit | Accuracy | Mean reward | Tokens | Tokens per success | Mean seconds | Above 768 |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Luna | Managed Agent | 174/200 | 87.0% | 0.8726 | 124,685 | 717 | 3.23 | 34 |
| Luna | Fresh brain | 155/200 | 77.5% | 0.7790 | 446,402 | 2,880 | 2.95 | 14 |
| Sol | Managed Agent | 185/200 | 92.5% | 0.9252 | 91,509 | 495 | 2.49 | 16 |
| Sol | Fresh brain | 185/200 | 92.5% | 0.9252 | 443,066 | 2,395 | 3.45 | 20 |

The fresh Luna brain gained eight answers and lost 27 against the Managed Agent.
The difference was −9.5 percentage points (exact two-sided McNemar p = 0.0019).
The fresh Sol brain gained eight and lost eight (p = 1).
Treat these comparisons as exploratory. Questions within a family can have similar structure.
The relay recorded no cognitive tool calls. This run cannot establish the effects of learning.

### Full credit by family

Each cell counts successes out of 25.

| Family | Luna managed | Luna fresh | Sol managed | Sol fresh |
| --- | ---: | ---: | ---: | ---: |
| Course scheduling | 22 | 20 | 25 | 22 |
| Shortest path | 24 | 20 | 25 | 25 |
| Knights and knaves | 24 | 25 | 25 | 25 |
| Zebra puzzles | 23 | 18 | 23 | 25 |
| Calendar arithmetic | 24 | 23 | 25 | 24 |
| Grid propagation | 8 | 5 | 15 | 17 |
| Cube rotation | 24 | 21 | 22 | 22 |
| Basic arithmetic | 25 | 23 | 25 | 25 |

## Quick comparison

The quick profile used a separate set of 24 questions per condition.

| Model | Condition | Full credit | Accuracy | Total tokens |
| --- | --- | ---: | ---: | ---: |
| Luna | Managed Agent | 22/24 | 91.7% | 14,846 |
| Luna | Fresh brain | 15/24 | 62.5% | 53,893 |
| Sol | Managed Agent | 20/24 | 83.3% | 10,636 |
| Sol | Fresh brain | 21/24 | 87.5% | 52,450 |

## Historical comparison

The [capped model](../2026-12-30-managed/README.md) left 49 full-profile answers blank.
Automatic output earned full credit on 13 of those 30 Luna cases and 10 of 19 Sol cases.
The remaining 26 received answers without full credit. The two runs used independent inference samples.
The [capped brain](../2026-12-30-dev/README.md) scored 152/200 with Luna and 171/200 with Sol.
Do not combine results from different output policies into a single baseline.

## Protocol

The [tested revision](https://github.com/Xin-Software/Orux/commit/100b2b6b219f533a5f4f5b87f4b49f39ce183473) used Reasoning Gym 0.1.25, Python 3.12 and PYTHONHASHSEED=0.
Seeds were 1454 for full and 454 for quick. All prompt and reference hashes matched the historical records.
The workflow split independent grid questions into groups of five for the full run.
Both models used low reasoning effort with the Responses API. The harness omitted max_output_tokens.
The provider selects output length within its own limits. The Managed Agent used no simulated context window.
The fresh brain retained its 32,768-token context fixture. Neither condition had external tools.
The Managed Agent started a new session per question. The fresh brain started a separate installation per question.
Timing excludes service startup. Managed Agent timing includes session creation.

Install the [harness dependencies](../../../tests/benchmarks/README.md) and run these commands from the repository root.

```sh
record=benchmarks/reasoning-gym/2026-12-30-automatic
python3 tests/benchmarks/report.py "$record/full.log" --profile full --arms managed fresh
python3 tests/benchmarks/report.py "$record/quick.log" --profile quick --arms managed fresh
```
