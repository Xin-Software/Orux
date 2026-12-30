# Public brain benchmarks

See the [benchmark records](../../benchmarks/README.md) for the dev baseline and comparisons.

Use Python 3.12 on Linux. Build the AI host with the SDK from the repository root.
Initialise the Xin.Libs submodule before the build.

```sh
git submodule update --init
dotnet build src/Orux.AI
python3 -m pip install reasoning-gym==0.1.25 websocket-client==1.9.0
export PYTHONHASHSEED=0
cd tests/benchmarks
python3 test_benchmarks.py
python3 gym_run.py --model gpt-6-luna --family course_schedule
```

The default run uses scripted answers. Discard scripted scores.
For paired Managed Agent and fresh brain runs, use `experiment/automatic-output` with the commit prefix `[automatic-gym]`.
This runs both profiles with automatic output length. Use a branch that contains the current harness.
For live brain comparisons, use the Host Reasoning Gym workflow on `experiment/public-brain-benchmarks`.
Start the push commit message with `[host-gym]` to run all quick conditions and the direct and fresh full conditions.
For the model baseline, start a commit message with `[managed-gym]` on `experiment/managed-agent-baseline`.
This runs the managed condition on both quick and full profiles.
The workflow uses the repository secret `ORUX_TESTING_OPENAI_KEY` only in the live step.
It prepares a separate developer account on each disposable runner.
For other live datasets, use the same isolation steps and add `--live` to each command.
Do not expose model credentials to the Host account.

## Reasoning Gym

Each model receives the same eight task families.
Quick uses three items per family and seed 454.
Full uses 25 items per family and seed 1454.
Qualification uses 50 items per family and seed 2454 with three repetitions.
Reserve the qualification items for decisions after development.
A different seed does not guarantee unique questions.

| Condition | Behaviour |
| --- | --- |
| managed | The model answers through one native Managed Agent activity in a new session. |
| direct | The model answers once. |
| review | The same model checks its draft in a second call. It receives no reference answer. |
| fresh | Orux starts a new Host installation for each question. |
| persistent | Orux keeps one default Host installation per family and repetition. |
| discovery | Orux also enables automatic Discovery and drains the queue after each turn. |
| sequential | Orux uses the existing sequential template with the same installation lifetime as persistent. |

Use `--arm managed` for the model baseline. The default selection preserves the original six conditions.
The managed workflow disables history and grants no tools. It does not configure a brain.
It uses one provider response per question. The relay can retry transport errors before receiving a valid response.
The metrics count the returned response and include its completion status and incomplete reason.
The timer includes session creation and excludes initial service setup and workflow publication.

Each question starts a separate conversation. The runner excludes Shell and external task tools.
The relay permits only the listed internal cognitive calls.
The Responses API uses low reasoning effort. The harness omits `max_output_tokens` so the provider selects the output length.
The provider can choose a default below the model maximum. Context and execution limits still apply.
The Managed Agent has no configured output cap or simulated context window.
The brain fixture retains its 32,768-token context window. Its relay sends no output cap to the provider.
The report rejects mixed output policies. The archived records without an output policy used 768 tokens per call.
The `limit` field records an incomplete response reason. The `maxCallOutput` field includes reasoning tokens.
The relay stops at 24 calls per turn. This limit does not equalise total token costs.
The runner measures response time after setup. Discovery time includes the queue drain.
A zero queue count gives no evidence about the effect of active Discovery.
Fresh prevents carry-over between questions. It retains cognitive tools during the turn.

The upstream scorer receives the trimmed answer. A blank or failed answer earns zero.
Full credit requires reward 1. Partial rewards contribute to the mean.
The exact string comparison is diagnostic. Multiple valid answers can earn full credit.
Transport errors stop the job. Preserve completed rows and resume independent trials with `--start` and exclusive `--stop`.
Restart a stateful sequence from its first question. Keep only one complete sequence.

Extract each workflow artifact into its own directory. Run the reports from this directory.

```sh
python3 report.py artifacts/*/quick.log
python3 report.py artifacts/*/full.log --profile full --arms direct fresh
```

The report rejects missing, duplicate, scripted and mismatched trials.
Include `managed` in `--arms` to use the model baseline for full-credit wins and losses.
Older datasets use direct inference when managed results are absent.
Use `--reference direct` to override the choice when both controls are present.
The exact two-sided McNemar probability assumes independent question pairs.
Treat family clusters and shared installations as possible dependencies. Treat exploratory comparisons as descriptive.
The report omits probabilities for repeated profiles.
For qualification, consistentFraction measures how often all repetitions agree on full credit or failure.
Use `--by-family` to inspect each family separately.

## Ordered datasets

The sequence runner accepts local JSON. Keep each dataset in its own environment.
Use a new output filename for each invocation. The default limit is one independent sequence.
Results contain model answers. Keep these files private.
The runner sends only the conversation content, dates, tasks and supplied source excerpts to the candidate.
It splits long Host requests into parts within one conversation.
Direct and fresh controls include all supplied conversation history at question time.
Persistent conditions receive each session once. They must retain or retrieve earlier content themselves.
Check input limits before using long histories with a direct model.

```sh
python3 sequences.py longmem longmemeval_oracle.json hypotheses.jsonl --arm persistent --model gpt-6-luna --limit 500
python3 sequences.py arena papers.json solutions.jsonl --arm persistent --model gpt-6-sol --arena-config math_bm25.json
python3 sequences.py agent_memory locomo0.json qa.jsonl --arm persistent --model gpt-6-sol --retest
python3 sequences.py swe SWE-Bench-CL-Curriculum.json patches.jsonl --arm fresh --model gpt-6-luna --limit 8
```

- [LongMemEval](https://github.com/xiaowu0162/LongMemEval) accepts the cleaned Oracle, S and M arrays.
  The adapter sorts sessions by date and strips evidence flags.
  Pass the hypotheses and original references to the upstream evaluate_qa.py script.
  Supply its judged JSON lines to sequence_report.py.
- [MemoryArena](https://github.com/ZexueHe/MemoryArena) uses the formal reasoning environment.
  Export the test split of ZexueHe/memoryarena, configuration formal_reasoning_math or formal_reasoning_phys, as a JSON array.
  Set PYTHONPATH to the upstream checkout. Start its matching environment server and supply the trusted environment configuration.
  The adapter submits final answers to the environment judge. It withholds rewards from the candidate.
- [AgentMemoryBench](https://github.com/solomoon313/AgentMemoryBench) uses the text questions assigned to sessions in data/locomo.
  The adapter scores the best token F1 across accepted answers.
  Retests repeat the questions after the final session. Report the change and previous full-credit answers lost.
  This subset excludes multimodal questions, unassigned questions and the separate model judge.
- [SWE-Bench-CL](https://github.com/thomasjoshi/agents-never-forget) uses the upstream curriculum order.
  The adapter generates patches from issues. It does not run generated code or grant repository access.
  Optionally pass `--contexts excerpts.json`. Key each entry by instance ID and supply base_commit and content.
  Use excerpts from the stated base revision. Exclude solutions and evaluation tests.
  Evaluate patches with the upstream SWE-bench Verified container harness. Supply its aggregate report to sequence_report.py.

Compare the same set of questions in each condition.

```sh
python3 sequence_report.py agent_memory qa.jsonl --baseline control.jsonl
python3 sequence_report.py arena solutions.jsonl
python3 sequence_report.py longmem judged.jsonl
python3 sequence_report.py swe report.json
```

These adapters measure selected capabilities. Report each protocol and subset when publishing results.
Avoid comparisons with leaderboard scores from different protocols.

## Compare the default brain with Decide

Use the same Host, model, seed, profile and grading rules for each comparison.
The `fresh` control runs the default brain.
The `decide` variant calls a native advisory workflow after orientation.
The `selective` variant first pays for one routing inference.
Only an exact `DIRECT` skips the adviser.
Both `DECIDE` and `RECONSIDER` request advice.
An invalid label requests advice and records a routing error.
The adviser cannot use tools. The foreground agent makes the final choice.

Run these commands on a prepared evaluation Host with the evaluation key.
Use a separate log for each model.

```bash
export PYTHONHASHSEED=0
for model in gpt-6-luna gpt-6-sol; do
  python tests/benchmarks/gym_run.py --model "$model" --live --profile quick \
    --arm fresh decide selective > "$model.gym.log"
  python tests/benchmarks/decision_cases.py --model "$model" --live > "$model.cases.log"
done
python tests/benchmarks/report.py gpt-6-{luna,sol}.gym.log --profile quick \
  --arms fresh decide selective --control fresh
```

On the decision branch, prefix a commit with `[host-decide]` to request the live quick matrix.
Use `[host-decide] baseline` to reuse the saved dev controls for quick and full runs.
Ordinary pushes run scripted checks only.
The report rejects missing trials, duplicates and unequal question or reference hashes.
Compare gains and losses against the control for each model. Include token use and elapsed time.

The operational cases use a separate installation per topic. Follow-ups keep the same conversation.
They test proposed actions and changed evidence at turn boundaries. They do not execute external actions.
Check `correct` separately from `routeCorrect`, `missed` and `unnecessary`.
The scripted checks supply routing labels to test workflow execution. They cannot measure judgement.
For stateful Gym runs, compare `persistent`, `decide-persistent` and `selective-persistent` from index zero.

Use the commit prefix `[host-decide] awareness` for the automatic-output experiment.
The aware arm permits internal functions explicitly. The guided arm adds optional usage cues.
The forecast-persistent arm adds a provisional choice and confidence before reasoning in hard_choices.py.
This estimate does not create a durable Predict record. The evaluator scores it without revealing the key.
Run awareness.py separately to distinguish recognition from voluntary invocation.

## Deliberation comparisons

Use `[host-deliberation]` at the start of a commit on the decision branch for the live matrix.
Run `python3 deliberation.py --model gpt-6-luna --shard 0 --smoke` for a scripted operational check.
Shards 0 through 5 each cover one case from all eight families.
Use `--family course_schedule --profile quick` instead of a shard for a Gym check.
Use `--live` only on a prepared dedicated Host. The harness shares one forecast across hidden, visible and challenge.
Scores include missing forecasts. Arm totals include shared costs so each arm represents standalone use.
For actual recorded usage, subtract the hidden arm's preparation cost twice from the sum of all arms.
