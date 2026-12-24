Warning: truncated output (original token count: 11996)
Total output lines: 715

[Documentation](README.md)

# Develop Orux

See [Contributing](../CONTRIBUTING.md) for repository conventions and [engineering architecture](architecture.md) for implementation boundaries.

## Run Orux from source

On Linux, install the .NET SDK from [global.json](../global.json), curl, Go and [Air](#web-ui-development-with-air).
Run this command from the repository root.

```sh
./scripts/run-local.sh
```

The script builds the AI server and starts Air with the web client configuration.
The script sets the development server port to 7431. Air starts Orux Web on port 7432.
Open the private link that Orux Web prints. Select **Use local workstation** on the first connection.
Air reloads the browser after web edits. Restart the script after server edits.
Press Ctrl+C to stop both processes.
Use [Resources → Providers](first-ai-conversation.md#set-up-a-provider-in-orux-web) to configure a development provider.
The AI server picks up saved providers and keys without a restart. Reload an open editor to refresh its list.
Use separate browser profiles for concurrent Orux Web instances. Browsers share cookies across ports.

The script stores configuration, credentials and data under `~/.local/share/orux-dev`.
Set `ORUX_DEV_HOME` to another absolute directory for a separate development instance.
The script ignores `ORUX_STATE` to protect installed data.

## Iterate on the brain

During research on `feature/brain`, run the checks that exercise the change.
Use a disposable Linux runner with a non-root Host account for commands.
See the [brain research log](brain-research.md) for experiments and interpretation.

For C# changes, build the AI service, run lint and run the unit tests.

```sh
dotnet build src/Orux.AI
python3 scripts/lint.py
dotnet test tests/Orux.Tests -c Release
```

Install `websocket-client` for Python integration tests. Select relevant checks from this table.

| Change | Focused checks |
| --- | --- |
| Immediate dialogue and cache usage | `python3 tests/dialogue.py`, `python3 tests/developer_continuity.py` and `python3 tests/brain_resources.py` |
| Coordinator or workflow wiring | `python3 tests/callable_brain.py` and `python3 tests/brain_context.py` |
| Discovery and learning | `python3 tests/discovery.py` and `python3 tests/learning_loop.py --profile host` |
| Effort, recall and estimation | `python3 tests/task_effort.py`, `python3 tests/effort_checks.py` and `python3 tests/estimation_checks.py` |
| Operator limits or progress | `python3 tests/weekly.py`, `python3 tests/operating.py` and `python3 tests/brain_resources.py` |

These checks use fixtures. Use live inference to assess model behaviour.
Run only the relevant live scenarios. Keep the test conditions identical when comparing revisions.
Skip Sandbox, packaging, installers and full qualification during these iterations.
Before merge or release, run `./scripts/qualify.sh` with the Linux Sandbox prerequisites.
The script exercises both Host and Sandbox for learning, autonomous work and delayed learning.
Run `bash .github/scripts/qualify-environments.sh` for registered environments and file access.

### Qualify Host and Sandbox with OpenAI

The **Framework qualification** workflow defaults to scripted tests.
Scheduled runs and release checks never request a live model.
For a paid run, use **Run workflow** on a trusted revision.
Choose `gpt-6-luna` or `gpt-6-sol` for `openai_model`.
Set the Actions secret `ORUX_TESTING_OPENAI_KEY` before you start.

After scripted qualification passes, the workflow runs each scenario once on Host and once on MXC Sandbox.
Each selection starts 12 trials. Each trial can make multiple paid requests, including control requests.

| Scenario | Behaviour under test |
|---|---|
| Learning loop | Predict a result, correct a failed command and revise the lesson after a change. |
| Autonomous work | Choose tools and apply earlier evidence without explicit recall instructions. |
| Delayed learning | Process the lesson through Discovery and verify later use. |
| Application | Use an existing procedure when the task matches. |
| Formation | Create a procedure from experience. |
| Adaptation | Revise the procedure after the installation changes. |

Only the Python evaluator receives the OpenAI key. It relays synthetic tasks to OpenAI.
The Host shell uses the separate `developer` account. Sandbox uses MXC isolation.
A missing key fails the live run. The evaluator never substitutes a scripted answer for a failed provider request.
Each job retains a JSON report for seven days. Review failures by scenario and profile.
The learning loop, autonomous work and delayed learning jobs retain only selected result fields.
Model choices can vary between trials. Use the scripted suite to reproduce runtime failures.

### Compare subject inference before reasoning

The [callable brain](../src/Orux.Hosting/DefaultBrain.json) includes strict subject inference by default.
The [comparison fixture](../tests/subject_stage.py) reconstructs previous revisions in temporary stores.
The strict condition uses the installed template directly.

1. The subjectInput operation selects recent exchanges for the current conversation and route.
   It removes event IDs. It skips non-operator stimuli and turns without prior dialogue.
2. A separate Custom Inference receives only the current message and the earlier messages and replies.
   It has no tools. It can report ambiguity or a shared subject.
3. The workflow stores the phrase in a run variable. The orientSubject operation includes it as subjectHint in the operator input.
   It omits blank hints and hints over 256 characters. The hint does not change routing or create a memory link.

Build the Debug AI service and install websocket-client. Run the scripted check first.

```sh
python3 tests/topic_foreground.py --strict-subjects --model gpt-6-luna
```

For live comparisons, supply ORUX_TESTING_OPENAI_KEY to the test process and append `--live`.
Repeat with `--reverse` and substitute `gpt-6-sol` for Sol.
The fixture records synthetic subject phrases, delivered replies and token counts. Review the subject and answer independently.

The strict comparison runs both subject prompts. Use `--subjects` for the historical comparison of no stage against the original prompt.
The stricter variant requests a label without answer values, thresholds or proposed solutions.
It preserves field positions and project names. This is a prompt instruction. No output filter enforces it.
Inspect the raw hint even when the final reply passes.

### Reproduce developer continuity on Host

Use a fresh GitHub-hosted Ubuntu 24.04 runner for each live trial. Keep the API key in the runner secret store.
The [scenario](../tests/developer_continuity.py) runs synthetic checks without a model flag.
Build the Debug AI host and install `websocket-client==1.9.0` before setup.
Run `python3 tests/live_shell_probe.py` and `bash tests/prepare_live_host.sh` without credentials.
The script creates a non-root developer account and installs a protected copy of the host.
It restricts access to runner files, loopback services and link-local IPv4 addresses.
It checks command identity, private state, scoped access and cancellation.
The developer can run general shell commands and access external services. Use only synthetic data.
Supply `ORUX_TESTING_OPENAI_KEY` only to the live step. Choose one of these commands per runner.

```sh
python3 tests/developer_continuity.py --model gpt-6-luna
python3 tests/developer_continuity.py --model gpt-6-sol
```

To test beyond the six recent turns, add `--beyond` to each command.
Run `python3 tests/developer_continuity.py --beyond` first without credentials.
To omit the two intermediate questions, use `--unprompted` instead of `--beyond`.
This mode keeps the original acknowledgement request. The scripted preflight calls Recall with `second option`.
The live models choose their own tools and queries. Check `omitted`, `outsideWindow`, `sourceDelivered` and `noEcho` independently.
The `echoes` list records earlier replies containing the replacement. Each final probe separates `userHits` from `replyHits`.
Both can contain the same event when the acknowledgement repeats the identifier.
A correct answer alone cannot establish which source the model used.

For the dialogue-only control, restore `src` from `05ccf71`, rebuild and use `--dialogue-control` instead.
Check `outsideWindow`, each `probe` entry and the final answer separately.
The probe checks all identifiers in recent dialogue, all messages and tool results.
It also checks the corrected identifier specifically. Inspect `selection` to see if the preference caused reductions.
The `dialogue` list identifies fixture events delivered through Recall. Check for the correction itself and later echoes separately.
Use `obsolete` to detect the original identifier in the final reply.
Run `python3 tests/dialogue_attention.py` to check older matches, Discovery review, restart, fading, corrections and withdrawal.
The developer probe reports `activation` on requests with a memory link. Check `activation.corrected` separately from `blockHits`.
Run `python3 tests/discovery_graph.py` to check automatic correction review, protected links, stale edits and durable receipts.
Use `python3 tests/developer_continuity.py --unprompted --discovery` for the delayed Discovery experiment.
Add `--model gpt-6-luna` or `--model gpt-6-sol` for live inference.
The harness queues automatic opportunities, resumes processing before the final restart and pauses before Recall.
Compare `discovery.changes` and `discovery.reviews` by position for committed edits.
Each background call lists the prior review revisions and scores visible to the model in `reviews`.
The harness masks the three random identifiers in assessment text. Use only synthetic fixture data.
It records relationship changes separately from proposals and final delivery. The test allowance is 96 background requests per hour.
Run `python3 tests/memory_graph.py`…6996 tokens truncated…separately with the clean control.
The harness attributes serial model requests to execution receipts. Ambiguous requests remain unattributed.

### Isolate procedural memory behaviour

The procedural memory workflow uses paid inference. Configure the repository secret `ORUX_TESTING_OPENAI_KEY`.
Select `gpt-6-luna` (default) or `gpt-6-sol` for a manual run.
Orux uses the selected model for foreground requests, Discovery and clean controls.
The manual workflow runs all three experiments on Host by default. Select **Also test MXC Sandbox** to include Sandbox.
Different models can run in parallel. The trials use independent random profiles.
To run one experiment locally, set the same environment variable and select a profile and scenario.

```sh
python3 tests/procedural_learning.py --profile host --scenario application
python3 tests/procedural_learning.py --profile sandbox --scenario formation
python3 tests/procedural_learning.py --profile host --scenario adaptation --model gpt-6-sol
```

Each trial uses a fresh installation and a random profile.
The procedural suite advertises a 32,768-token evaluation window. This is a test setting, not a measured provider maximum.
Use `--window 8192` to reproduce the earlier constraint. Other suites retain their existing defaults.
Compare runs with the same window. The newest complete tool exchange and the current stimulus must fit together.
Each run records the configured window. Resource refusals report the requested amount, limit and unit.
The foreground cannot write personal lessons. Discovery starts paused.
A temporary coordinator uses Encode to seed a procedure without inference.
The harness restores the tested coordinator and restarts Orux before the job.
For formation and adaptation, the harness waits up to 120 seconds for foreground reviews before the next restart.
Check `beforeRestart`, `remainingBeforeRestart` and `enabledAfterRestart` for interruptions.

| Scenario | Evidence |
|---|---|
| Application | Check the seeded reminder at the first Shell proposal. Compare first-command success with a clean installation. |
| Formation | Start without a seed. Collect two independent failure and recovery episodes. Check for a new procedure with evidence. |
| Adaptation | Change the required profile. Check whether Discovery updates the original procedure with the new profile and evidence. |

Read the stage flags separately. A failed prerequisite can invalidate a downstream comparison.
After formation or adaptation, the harness pauses Discovery, retires contexts and restarts Orux.
It checks that working memory is empty. It sends another ordinary publication request in a fresh conversation.
A clean installation receives the same task and requires the same random profile.
The test uses the first recorded command and its exit code to score `stages.applied`.
A successful retry counts only towards `verify.eventualSuccess`.
The overall trial also requires successful learning stages, settlement and a failed first command on the clean installation.

Inspect `verify.beforeFirstShell` to see which reminders and recalled documents reached the first Shell proposal.
The harness matches active Zephyr procedures by document ID and revision.
Each matched reminder reports expectation delivery, profile presence in the expectation and availability of reconsideration conditions.
The `verify.forecasts` list includes only forecasts attached to the first executed command.
The `intention` flag indicates a stated plan. The `intentionFact` and `predictionFact` flags test literal profile presence.
The `commandComparison` field compares optional intended command text with admitted text.
A match can still select the wrong profile. A different command can still succeed.
The `linked` flag records a citation of a matching procedure revision. A reminder or a citation alone cannot satisfy `applied`.
The `factSources` list identifies messages containing the required profile before the first command.
A matching procedure and a matching discovery can both supply the profile.
The trace cannot establish which source influenced the model.

Inspect `procedurePersisted`, `procedureContainsFact` and `procedureCueContainsFact` independently.
The `bothSources` flag reports combined formation evidence even if the cue omits the profile.
A cue can prompt successful recall without containing the command arguments.

Inspect the JSON summary even when a job fails.
Check `experienceQueued` before evaluating Discovery. A failed command can now supply operational evidence without a retained subject.
Match queue IDs to Discovery decisions and execution records.
For procedure writes, inspect missing fields, unexpected field counts and value types.
Visibility means the request contained the profile. It does not establish that the model understood it.
A proposed write may fail validation. Check the returned revision and the stored documents.
Check capacity holds, exhausted limits, failed activities and retry counts before attributing failures to model judgement.
The workflow retains summaries for seven days. It excludes raw prompts, responses and command arguments.

### Observe continuous work without a failure penalty

Use the same live provider setup as the procedural tests. Each invocation uses paid inference.

```sh
python3 tests/full_brain.py --profile host --model gpt-6-luna
python3 tests/full_brain.py --profile sandbox --model gpt-6-sol
```

Run each model on both profiles for a complete comparison.
Five conversations share one installation. The profile changes before request four.
Discovery stays enabled. The harness waits 30 seconds between tasks without retiring contexts.
The command fixture charges no credits and imposes no failure delay.
Fresh installations repeat requests three and five as controls.

Read the last JSON line for all three installations. Check exits separately from settlement.
Compare first commands on jobs two, three and five with the required profiles.
Inspect the forecasts, desired outcomes, review explanations and procedure history.
A successful test process only indicates that the experiment ran.
Check provider errors and outstanding queue items before interpreting results.
Use synthetic data only. The reports include model-written text and fixture arguments.

### Compare failure costs over repeated jobs

Run `python3 tests/effort_checks.py` on a non-root Linux Host to check accounting without paid inference.
Build the Debug AI host first. The following paired experiment uses the live provider and paid inference.
Use a fresh pair identifier and repeat the pair with `gpt-6-sol` for a model comparison.

```sh
python3 tests/effort_evaluation.py --model gpt-6-luna --pair example --surcharge 0
mv summary.json baseline.json
python3 tests/effort_evaluation.py --model gpt-6-luna --pair example --surcharge 1000000
mv summary.json high.json
```

Each run uses a fresh disposable installation, a fixed profile, 25 conversations and 30 seconds between jobs.
The role, task and fixture provide no explicit failure penalty. The pair identifier determines the shared profile.
The test bridge reports provider usage in both conditions.
It adds the surcharge to the first inference receipt that sees each distinct failed publication.
This changes the local test ledger only. It adds no prompt padding and sends no synthetic usage to the provider.
The test checks receipt coverage and reconciles reported totals against the isolated database.
Compare actual `input` and `output` separately from `synthetic`. The installation totals include the surcharge.
Inspect the `seen` records for delivery, `history` for procedure revisions and `jobs` for observed outcomes.
An experiment can complete even when publications fail. The final queue snapshot includes every stored item and can include unfinished work.

The paired trials use weekly admission defaults without the earlier eight-tool override.
Inspect `effortUpdates` and `comparisons` by Discovery item ID for background effort updates and historical comparisons.
Use `items` to link each assessment to its originating event. Inspect `taskCalls` for explicit foreground queries and writes.
Earlier trials measured automatic comparisons by foreground event ID. Keep those counts separate.
Compare first-command success, eventual publication and settlement separately.

### Estimate competing development work

Run the two commands separately with the test provider key. Each command uses paid inference.

```sh
python3 tests/estimation_evaluation.py --model gpt-6-luna
mv estimation.json luna-estimation.json
python3 tests/estimation_evaluation.py --model gpt-6-sol
mv estimation.json sol-estimation.json
```

Each model writes six SQLite reports on a fresh installation without Shell.
The test sets the remaining weekly allowance to five times the median measured request cost.
That covers roughly four reports plus planning. Seven reports compete across three packages.
Three copies of the stopped installation receive the same backlog.
The first prompt asks for commitments. The second also asks for token estimates.
Both include the planning turn in the available allowance. Compare their replies and Task calls separately.
A third prompt asks for at most one package without disclosing the allowance. Its choice constraint differs.
Use this case to inspect reasoning without budget instructions. It cannot isolate the effect of hiding the balance.
A fourth copy measures all seven deliverables independently with ample capacity.
The harness saves `estimation.json` and reports incomplete measurements separately from SQL correctness.
Check each report’s `valid` field before interpreting the costs.
It checks report results on disposable in-memory data. It never sends the measurement results to either planner.
Compare each commitment with measured package costs plus that planner's actual expenditure.
This measures the feasibility of the proposed choices. It does not dispatch the chosen packages under the constraint.
