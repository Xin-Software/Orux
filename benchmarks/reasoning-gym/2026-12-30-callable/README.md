# Callable Decide on Host, 30 December 2026

[Benchmark index](../../README.md) · [Dev baseline](../2026-12-30-dev/README.md) · [Earlier decision variants](../2026-12-30-decide/README.md)

Keep the default brain. Neither model requested advice in 544 turns with the optional tool available.
The scripted integration exercised both invocation and bypass. The live comparison measures the effect of offering the tool.
It cannot establish the quality of voluntarily requested advice.

## Reasoning Gym

[Full trials](full.log) · [Quick trials](quick.log)

| Profile | Model | Arm | N | Solved | Mean reward | Gained | Lost | Paired p | Tokens | Mean seconds | Failed |
|---|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| full | luna | fresh | 200 | 152 | 0.7699 | — | — | — | 448129 | 3.03 |
| full | luna | callable | 200 | 152 | 0.7734 | 21 | 21 | 1 | 462023 | 3.27 |
| full | sol | fresh | 200 | 171 | 0.8551 | — | — | — | 433616 | 3.13 |
| full | sol | callable | 200 | 176 | 0.88 | 10 | 5 | 0.3018 | 441466 | 2.8 |
| quick | luna | fresh | 24 | 17 | 0.7412 | — | — | — | 52788 | 2.92 |
| quick | luna | callable | 24 | 16 | 0.7045 | 2 | 3 | 1 | 55537 | 3.65 |
| quick | sol | fresh | 24 | 20 | 0.8333 | — | — | — | 51765 | 3.22 |
| quick | sol | callable | 24 | 20 | 0.8337 | 2 | 2 | 1 | 51924 | 2.73 |

All 448 new questions matched the saved fresh controls on seed, prompt hash and reference hash.
We used the exact two-sided McNemar test for full credit. Mean reward includes partial credit.
The control ran earlier. Provider variation and related questions within families limit inference.
Luna returned an invalid brain disposition on grid propagation index 21. The harness counted it as zero.

## Operational choices

[Trial metrics](operational.log) · [Generator and scorer](../../../tests/benchmarks/hard_choices.py)

Each arm received identical prompts across 24 independent conversations. We checked the hashes for both turns.
Each second turn supplies revised evidence. The optimal choice changes in 16 conversations and remains stable in eight.
We scored actual option costs against the least expensive feasible choice. The models saw no grading keys.
These are simulated choices. The harness did not execute the proposed actions.

| Model | Arm | First /24 | Revised /24 | Total /48 | Infeasible | Tokens | Mean seconds | Adviser calls |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| luna | callable-persistent | 22 | 17 | 39 | 0 | 113933 | 2.8 | 0 |
| luna | persistent | 20 | 14 | 34 | 1 | 111043 | 2.66 | 0 |
| luna | selective-persistent | 23 | 16 | 39 | 1 | 178776 | 5.58 | 48 |
| luna | decide-persistent | 24 | 20 | 44 | 0 | 154822 | 4.86 | 48 |
| sol | callable-persistent | 23 | 24 | 47 | 0 | 109037 | 2.55 | 0 |
| sol | persistent | 24 | 24 | 48 | 0 | 107318 | 2.39 | 0 |
| sol | selective-persistent | 24 | 24 | 48 | 0 | 169422 | 5.12 | 48 |
| sol | decide-persistent | 24 | 24 | 48 | 0 | 143253 | 3.49 | 48 |

Luna gained 12 correct answers and lost two with automatic advice.
Across whole conversations it improved in 11, declined in two and tied in 11.
The four templates each contributed 12 turns.

| Luna | Control | Always | Selective | Callable |
|---|---:|---:|---:|---:|
| Release risk | 9 | 11 | 10 | 10 |
| Delegation deadlines | 8 | 11 | 8 | 9 |
| Timeout recovery | 10 | 12 | 10 | 10 |
| Dependency screening | 7 | 10 | 11 | 10 |

The router requested advice on every operational turn. Its extra call yielded no savings.
Sol solved every control case. The suite cannot measure further improvement at that level.
Use new templates and repeated runs before generalising. The two turns share context and the templates repeat.
The role requires one letter and prohibits external tools. This could discourage optional internal calls.

## Diagnostic replays

[Replay log](replay.log)

We repeated six Luna trials separately. All question and reference hashes matched the previous run.
These replays do not contribute to benchmark totals.

| Family | Index | Arm | Replay observation |
|---|---:|---|---|
| Zebra puzzles | 16, 24 | Decide | Both received advice and earned full credit. |
| Zebra puzzles | 1 | Selective | The adviser used all 768 output tokens and returned no text. |
| Grid propagation | 12 | Selective | Advice reached the foreground. The answer earned no full credit. |
| Grid propagation | 1 | Decide | An invalid disposition recurred despite delivered advice. |
| Grid propagation | 18 | Decide | The disposition recovered. The answer still missed full credit. |

The original logs lacked output lengths and limit reasons. The replay establishes one possible failure mechanism.
It cannot explain all four historical delivery gaps. Delivery means the text appeared in the next model input.
We did not retain response text. We cannot infer reliance on advice from delivery alone.

## Protocol

[Run 52851369107](https://github.com/Xin-Software/Orux/actions/runs/52851369107) tested [46f2345](https://github.com/Xin-Software/Orux/commit/46f2345efc5863008cbce4e657ed19124baa3cbb).
The 838 live turns used 1,371 provider calls and 2,131,312 tokens.
Both gpt-6-luna and gpt-6-sol used the Responses API with low effort and 768 output tokens per call.
Reasoning Gym 0.1.25 used Python 3.12, PYTHONHASHSEED=0, quick seed 454 and full seed 1454.
Gym used a fresh Host installation per question. Operational cases retained state only within each two-turn conversation.
Timing excludes installation. No qualification profile ran.

To repeat the live matrix on the experiment branch, prefix a commit with `[host-decide] callable`.
Use `--arm callable` for independent Gym questions. Use `--arm callable-persistent` for stateful sessions.
