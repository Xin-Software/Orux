# Decide on Host, 30 December 2026

[Benchmark index](../../README.md) · [Dev control](../2026-12-30-dev/README.md) · [Full](full.log) · [Quick](quick.log) · [Operational](operational.log)

Keep the default brain. Neither variant improved full-credit accuracy. Both increased token use and latency.

## Full Reasoning Gym comparison

| Model | Arm | Solved | Accuracy | Mean reward | Gained | Lost | Paired p | Tokens | Mean seconds | Failures |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| luna | fresh | 152/200 | 76.0% | 0.7699 | 0 | 0 | — | 448,129 | 3.03 | 1 |
| luna | decide | 146/200 | 73.0% | 0.7331 | 15 | 21 | 0.405 | 641,646 | 5.07 | 2 |
| luna | selective | 146/200 | 73.0% | 0.7360 | 16 | 22 | 0.418 | 708,216 | 5.54 | 0 |
| sol | fresh | 171/200 | 85.5% | 0.8551 | 0 | 0 | — | 433,616 | 3.13 | 0 |
| sol | decide | 170/200 | 85.0% | 0.8535 | 7 | 8 | 1.000 | 605,472 | 4.99 | 0 |
| sol | selective | 168/200 | 84.0% | 0.8403 | 9 | 12 | 0.664 | 671,394 | 5.44 | 0 |

Each comparison uses the saved fresh control for that model. Gained and lost count changes in full credit.
The exact two-sided McNemar tests found no significant accuracy change at 5%. This does not establish equivalence.
We used one attempt per question. Related questions within families can limit independence.
The control ran earlier, so provider variation can affect comparisons.

| Family | Luna fresh | Luna Decide | Luna selective | Sol fresh | Sol Decide | Sol selective |
|---|---:|---:|---:|---:|---:|---:|
| basic_arithmetic | 22 | 22 | 21 | 25 | 25 | 25 |
| calendar_arithmetic | 23 | 22 | 21 | 24 | 23 | 23 |
| color_cube_rotation | 15 | 16 | 16 | 23 | 20 | 18 |
| course_schedule | 21 | 22 | 21 | 21 | 23 | 24 |
| knights_knaves | 24 | 24 | 24 | 25 | 24 | 25 |
| rotten_oranges | 2 | 1 | 1 | 3 | 5 | 6 |
| shortest_path | 24 | 22 | 23 | 25 | 25 | 25 |
| zebra_puzzles | 21 | 17 | 19 | 25 | 25 | 22 |

Each family has 25 questions. Treat family differences as exploratory.
Selective routing skipped 59 Luna calls and 61 Sol calls. It required 200 routing calls per model.
Always-on Decide returned two invalid brain dispositions for Luna on grid propagation. Both scored zero.
The relay could not confirm advice delivery for four completed Luna calls. Three involved zebra puzzles. One involved grid propagation.
All four scored zero. The logs cannot establish the cause.

## Quick Reasoning Gym comparison

| Model | Arm | Solved | Accuracy | Mean reward | Gained | Lost | Paired p | Tokens | Mean seconds | Failures |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| luna | fresh | 17/24 | 70.8% | 0.7412 | 0 | 0 | — | 52,788 | 2.92 | 0 |
| luna | decide | 17/24 | 70.8% | 0.7087 | 3 | 3 | 1.000 | 77,769 | 5.77 | 0 |
| luna | selective | 17/24 | 70.8% | 0.7087 | 5 | 5 | 1.000 | 83,129 | 5.98 | 0 |
| sol | fresh | 20/24 | 83.3% | 0.8333 | 0 | 0 | — | 51,765 | 3.22 | 0 |
| sol | decide | 19/24 | 79.2% | 0.7917 | 1 | 2 | 1.000 | 72,692 | 5.31 | 0 |
| sol | selective | 19/24 | 79.2% | 0.7917 | 1 | 2 | 1.000 | 80,862 | 5.85 | 0 |

## Operational cases

| Model | Persistent control | Always advise | Selective | Correct routing |
|---|---:|---:|---:|---:|
| Luna | 17/17 | 17/17 | 16/17 | 17/17 |
| Sol | 17/17 | 17/17 | 17/17 | 17/17 |

Each model skipped three routine requests and requested advice on eight decisions and six reconsiderations.
Luna missed the initial publication choice with selective routing.
The control reached the maximum score for both models. These cases leave no room to demonstrate improvement.
They measure proposed choices at turn boundaries. They do not test external actions.

## Protocol

[Host run 52846213768](https://github.com/Xin-Software/Orux/actions/runs/52846213768) tested [7a96bcf](https://github.com/Xin-Software/Orux/commit/7a96bcfdb735ae0e0b191d53d00435d5f3d7d5d8) with dev at 706f987.
The run added 896 Gym trials and 102 operational turns. It used 2,426 calls and 3,189,565 tokens.
The harness checked all prompt and reference hashes against the saved fresh trials. No qualification profile ran.
The Responses API used gpt-6-luna and gpt-6-sol with low effort and 768 output tokens per call.
Python 3.12 used PYTHONHASHSEED=0 and Reasoning Gym 0.1.25. Full used seed 1454. Quick used seed 454.
Each Gym trial used a new Host installation. Operational turns shared state within a topic.
The harness disabled external tools. Timing excludes installation. A reward of one counts as solved.

## Reproduce the comparison

Run from the repository root with the harness dependencies installed.

```bash
for profile in quick full; do
  python3 - "$profile" <<'PY' > "$profile-control.tmp"
import json, sys
with open(f"benchmarks/reasoning-gym/2026-12-30-dev/{sys.argv[1]}.log") as source:
    for line in source:
        if json.loads(line[7:])["arm"] == "fresh":
            print(line, end="")
PY
  python3 tests/benchmarks/report.py "$profile-control.tmp" \
    "benchmarks/reasoning-gym/2026-12-30-decide/$profile.log" \
    --profile "$profile" --arms fresh decide selective --control fresh
done
```
