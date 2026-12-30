# Managed Agent model baseline on Host

[Benchmark index](../../README.md) · [Full trials](full.log) · [Quick trials](quick.log) · [Original dev brain](../2026-12-30-dev/README.md)

Use this 30 December 2026 record as the model baseline for independent Reasoning Gym questions.
Compare each candidate brain with the Managed Agent on the same model and profile.

## Full profile

Each model received 200 questions, with 25 questions per family.

| Model | Full credit | Accuracy | Mean reward | Total tokens | Tokens per success | Mean time |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Luna | 161/200 | 80.5% | 0.8084 | 111,831 | 695 | 2.66 s |
| Sol | 177/200 | 88.5% | 0.8851 | 81,219 | 459 | 2.05 s |

All 49 blank answers reached the 768-token output limit. The provider reported `max_output_tokens` for each.
Luna reached the limit on 30 questions. Sol reached it on 19.
Grid propagation accounted for 43 of these cases. Keep these failures in the denominator.
Use a separate baseline for experiments with different output limits.

### Full-credit answers by family

| Family | Luna managed | Luna fresh brain | Sol managed | Sol fresh brain |
| --- | ---: | ---: | ---: | ---: |
| Course scheduling | 22 | 21 | 25 | 21 |
| Shortest path | 25 | 24 | 24 | 25 |
| Knights and knaves | 25 | 24 | 25 | 25 |
| Zebra puzzles | 22 | 21 | 25 | 25 |
| Calendar arithmetic | 22 | 23 | 25 | 24 |
| Grid propagation | 0 | 2 | 6 | 3 |
| Cube rotation | 20 | 15 | 22 | 23 |
| Basic arithmetic | 25 | 22 | 25 | 25 |

### Original dev brain against Managed Agent

A gain means the fresh brain earned full credit where the Managed Agent fell short. A loss means the reverse.

| Model | Fresh brain | Gains | Losses | Accuracy change | Total token ratio | Paired p |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Luna | 152/200 | 10 | 19 | −4.5 percentage points | 4.01× | 0.136 |
| Sol | 171/200 | 4 | 10 | −3.0 percentage points | 5.34× | 0.180 |

Neither accuracy difference reached the 5% significance threshold. These questions do not measure learning across sessions.

## Quick profile

The quick profile used 24 separate questions per model. All four blank answers reached the output limit on grid propagation.

| Model | Full credit | Accuracy | Total tokens | Mean time |
| --- | ---: | ---: | ---: | ---: |
| Luna | 21/24 | 87.5% | 12,861 | 3.00 s |
| Sol | 20/24 | 83.3% | 9,417 | 2.22 s |

## Protocol

The [Host run](https://github.com/Xin-Software/Orux/actions/runs/52851828244) used [commit e5bfb7a](https://github.com/Xin-Software/Orux/commit/e5bfb7a9c474f911b0fe334d856e9e12849249a5).
Each question started a new session. The workflow passed the question to one native Managed Agent activity and returned its answer.
The agent had no history, tools, brain configuration, Discovery or review step.
Each question received one model response. Transport retries can repeat a request before a valid response arrives.

Both models used the Responses API with low reasoning effort and a 768-token output limit.
The runner used Python 3.12, PYTHONHASHSEED=0 and Reasoning Gym 0.1.25.
The full profile used seed 1454. The quick profile used seed 454.
The timer includes session creation and excludes service startup and workflow publication.

Prompt and reference hashes match the earlier dev run for every question.
The two runs took place at different times. They did not share inference samples or a fixed total token budget.
A full-credit answer earns a reward of 1. The mean reward includes partial credit.
Blank and failed answers earn zero. The paired comparison uses the exact two-sided McNemar test.
Treat the results as descriptive because questions within each family can share structure.

## Reproduce the comparison

Install the [harness dependencies](../../../tests/benchmarks/README.md) and run these commands from the repository root.
The report uses the saved metrics without contacting a model.

```sh
model=benchmarks/reasoning-gym/2026-12-30-managed
brain=benchmarks/reasoning-gym/2026-12-30-dev
python3 tests/benchmarks/report.py "$model/full.log" --profile full --arms managed
python3 tests/benchmarks/report.py "$model/full.log" "$brain/full.log" --profile full --arms managed direct fresh
python3 tests/benchmarks/report.py "$model/quick.log" "$brain/quick.log" --arms managed direct review fresh persistent discovery sequential
```

Use `--by-family` for individual task families. Use `--reference direct` to compare with the earlier direct inference control.
