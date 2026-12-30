# Reasoning Gym on Host — dev baseline

Use the [automatic output baseline](../2026-12-30-automatic/README.md) for new comparisons.

[Benchmark index](../../README.md) · [Harness](../../../tests/benchmarks/README.md) · [Full trials](full.log) · [Quick trials](quick.log)

On 30 December 2026, both models earned less full credit with fresh Orux than with direct inference.
Orux used 4.1 times as many tokens for Luna and 5.3 times as many for Sol.
Neither paired accuracy difference reached the 5% significance threshold.

## Full comparison

Use **fresh** as the default brain baseline for independent questions. Use **direct** as the underlying model control.
Each model received the same 200 questions. Each family contributed 25 questions.

| Model | Condition | Full credit | Accuracy | Mean reward | Tokens | Tokens per success | Mean seconds |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Luna | Direct | 161/200 | 80.5% | 0.8052 | 108,933 | 677 | 2.46 |
| Luna | Fresh | 152/200 | 76.0% | 0.7699 | 448,129 | 2,948 | 3.03 |
| Sol | Direct | 178/200 | 89.0% | 0.8901 | 81,637 | 459 | 2.09 |
| Sol | Fresh | 171/200 | 85.5% | 0.8551 | 433,616 | 2,536 | 3.13 |

| Model | Fresh gained | Fresh lost | Accuracy change | Exact paired p |
| --- | ---: | ---: | ---: | ---: |
| Luna | 11 | 20 | −4.5 percentage points | 0.150 |
| Sol | 2 | 9 | −3.5 percentage points | 0.065 |

The paired test compares full credit on identical questions. Related problems within families can limit independence.

### Full-credit answers by family

| Family | Luna direct | Luna fresh | Sol direct | Sol fresh |
| --- | ---: | ---: | ---: | ---: |
| Course scheduling | 24 | 21 | 25 | 21 |
| Shortest path | 24 | 24 | 24 | 25 |
| Knights and knaves | 24 | 24 | 25 | 25 |
| Zebra puzzles | 20 | 21 | 25 | 25 |
| Calendar arithmetic | 25 | 23 | 25 | 24 |
| Grid propagation | 1 | 2 | 5 | 3 |
| Cube rotation | 18 | 15 | 24 | 23 |
| Basic arithmetic | 25 | 22 | 25 | 25 |

Direct Luna returned 31 blank answers. Direct Sol returned 20. Grid propagation accounted for 43 of these 51 blanks.
Fresh Luna returned one blank answer. Fresh Sol returned none. The logs do not establish why responses were blank.

## Quick comparison

Each condition used the same 24 questions, three per family. The quick and full profiles used different questions.

| Condition | Luna full credit | Sol full credit | Luna tokens | Sol tokens |
| --- | ---: | ---: | ---: | ---: |
| Direct | 20/24 | 23/24 | 12,993 | 9,171 |
| Self-review | 19/24 | 19/24 | 24,982 | 19,338 |
| Fresh | 17/24 | 20/24 | 52,788 | 51,765 |
| Persistent | 19/24 | 19/24 | 55,357 | 53,303 |
| Automatic Discovery | 19/24 | 19/24 | 55,099 | 52,798 |
| Sequential | 19/24 | 19/24 | 57,965 | 44,840 |

The relay recorded no cognitive tool calls in either profile. Discovery received no queued work.
These results cannot establish whether active memory retrieval or background learning improves reasoning.
The sequential condition recorded two failed turns per model.

## Protocol and provenance

- The runs used the unchanged brain from dev commit `4b7364c`. The harness entered dev at `10919b9`.
- [Main run](https://github.com/Xin-Software/Orux/actions/runs/52841657213) used `62bb20b` and produced 1,059 trials.
- [Recovery run](https://github.com/Xin-Software/Orux/actions/runs/52842376836) used `d4e130c` after a provider response interrupted Luna course scheduling.
  It supplied four direct and 25 fresh missing trials. The record excludes the earlier mixed-transport pilot.
- The combined record contains 1,088 trials, 1,245 inference calls and 1,562,714 tokens. No qualification trials ran.
- Reasoning Gym 0.1.25 used seed 1454 for full and 454 for quick. Python 3.12 used PYTHONHASHSEED=0.
- The Responses API used gpt-6-luna and gpt-6-sol with low effort and 768 output tokens per call.
- The harness disabled external execution tools. Fresh Orux started a separate Host installation for each question.
- Accuracy counts rewards of 1. Mean reward includes partial credit. Failed or blank answers score zero.
- Time excludes installation setup. The Discovery condition includes queue processing time.

## Verify the recorded results

Install the [harness dependencies](../../../tests/benchmarks/README.md). Run these commands from the repository root.
They score the saved records without model calls. Add `--by-family` for individual task families.

```sh
record=benchmarks/reasoning-gym/2026-12-30-dev
python3 tests/benchmarks/report.py "$record/full.log" --profile full --arms direct fresh
python3 tests/benchmarks/report.py "$record/quick.log" --profile quick
```
