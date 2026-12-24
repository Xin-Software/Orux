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
Use Host for individual command experiments.
Run the [quick scripted suite](#choose-a-scripted-test-suite) to check a complete design change.
Reserve packaging and installation tests for full qualification.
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
Run `python3 tests/memory_graph.py` to check index rebuilding, correction chains, scope, revisions and withdrawal after replay.
The developer probe records relationships between fixture exchanges as ordered arrays of source, target, kind and origin.
Run `python3 tests/dialogue_recall.py` for index rebuilding, keyword retrieval, source order, route isolation and exclusions.
Run `python3 tests/conversation_blocks.py` for checkpoint settlement, historical excerpts, Discovery offers and index rebuilding.
Run `python3 tests/checkpoint_recovery.py` on Linux for stale writes, interrupted Host review and receipt replay.
Inspect `blockHits`, `checkpointHit` and `userHits` separately in each final probe.
The first request can already contain the answer. The `sourceDelivered` check only scores retrieval through Recall.
Run `python3 tests/brain_sections.py` for forced pressure, restart and 201 Host commands.

Save `summary.json` before the next run. Review individual checks even when the process succeeds.
Use `--baseline` only with the old service build. The flag labels the trial and changes synthetic expectations.
For the original comparison, restore the complete `src` tree from `aa78ff5` in a separate clean worktree.
Keep the current harness in both builds. Rebuild the AI executable before testing.
Live trials record requested, repeated, extra and malformed shell proposals. They do not log command arguments.
The scripted control still supplies the fixture commands. Each trial uses new workspace data.

## Choose a scripted test suite

| When | Local command | GitHub Actions workflow |
|---|---|---|
| During design changes | `./scripts/qualify.sh quick` | **Quick scripted checks** |
| After several iterations and before merging | `./scripts/qualify.sh full` | **Framework qualification** with `openai_model` set to `scripted` |

Both suites use scripted inference. Neither needs an API key.
Use a non-root Linux account with the Sandbox prerequisites to exercise both Host and Sandbox.
Run lint separately for C# changes.

**Quick** builds Debug and runs all .NET unit tests.
It checks workflow publication and loops, brain activation, subject selection, dialogue, context management and checkpoint recovery.
It checks memory relationships, Discovery and task effort.
It runs the learning loop on both Host and Sandbox.
Use focused tests from the table above for areas outside this selection.

**Full** includes the quick scenarios, Release tests, pressure, restart, autonomous work, delayed learning, packaging and installation.
The full GitHub workflow also checks Windows, Chromium, ARM64 packages and x86-64 operations.
The operational checks include the 15-minute endurance test.
For local endurance testing, run `./scripts/qualify.sh operational` after the full build.
Running `./scripts/qualify.sh` without arguments still selects the full source suite.

### Prepare a local run

Install the exact Linux SDK in `global.json`, Python 3.12 and Node.js for Pyright. From a clean checkout:

```sh
python3 -m venv .venv
. .venv/bin/activate
python -m pip install websocket-client==1.9.0 uv==0.13.1
./scripts/qualify.sh
```

The full workflow runs the same script. It restores centrally pinned packages, builds Debug and Release, runs the .NET tests, qualifies Elsa persistence across three processes and exercises Microsoft Agent Framework with an offline provider. It then exercises both service profiles, workflow invocation and authoring, independent module activities and provider sessions, checks formatting and assembles the archives. Set `ORUX_NATIVE_SHELL_TEST=1` to require MXC execution on Linux. Run `bash .github/scripts/qualify-environments.sh` for isolation and recovery checks.

Run `python3 tests/subject_stage.py` to check template adoption and restoration on the current schema.
Run `python3 tests/commitments.py` to check delayed work across active and retired subjects.

The ModuleAuthoring qualification host supplies compiled test tools when `ORUX_TEST_TOOLS=1`.
Use its binary for `scripts/measure-types.py`. Production hosts do not include these fixtures.

Production code lives in `src/`, clients in `clients/`, application tests in `tests/` and independent framework and module probes in `tests/qualification/`. Both release hosts cross-publish for Linux x64 and ARM64. Service tests execute the binary matching the local architecture.

## Python library

Run `./orux/check.sh` to check the [standalone package](../orux/README.md).
Run `cd orux && uv build` to build it independently.
Orux.Tools links the sources from `orux/src/orux` into the read-only runtime directory.
The MXC launcher and typed workspace adapter stay in `src/Orux.Tools/runtime`.
Neither host needs uv, Node.js, a package download or a separate Python library installation.

## NuGet dependencies

Pin each direct dependency once in [Directory.Packages.props](../Directory.Packages.props).
Use an exact version such as `[1.2.3]`. Add a versionless `PackageReference` to each project
that needs the dependency. Avoid project-specific versions.

Let NuGet resolve transitive dependencies. If projects resolve different versions of a package,
review their requirements and select one compatible version in the central file.
Remove alignment pins when all projects agree without them.
Run `python3 scripts/lint.py` to verify the resolved versions across all projects.
Central version pins do not record package content hashes.

## Release archives

Build self-contained release packages from the repository root. Install the SDK pinned in [global.json](../global.json), Go as specified by [go.mod](../clients/web/go.mod), and the installer utilities listed in [Get started](getting-started.md#install-on-linux).

```bash
dotnet restore Orux.slnx
version=$(sed -n 's/.*<Version>\(.*\)<\/Version>.*/\1/p' Directory.Build.props)
./scripts/package-release.sh
clients/web/release/package.sh "$version" "$PWD/artifacts/v$version"
./scripts/release-checksums.sh "$PWD/artifacts/v$version"
(cd "artifacts/v$version" && sha256sum -c SHA256SUMS)
```

The two server profiles are built for Linux x64 and ARM64. The web package matches the build machine's Linux architecture. The archive directory contains the installers, packages and combined checksum manifest.

To exercise both installers from these local packages, run the following from the same checkout and terminal. Use a disposable Linux account or VM to keep this installation separate from any existing Orux data. The installers create the same per-account installation as the public release path.

```bash
mirror=$(mktemp -d)
mkdir -p "$mirror/download"
ln -s "$PWD/artifacts/v$version" "$mirror/download/v$version"
ORUX_RELEASE_BASE="file://$mirror" bash "artifacts/v$version/install.sh" --version "v$version"
ORUX_RELEASE_BASE="file://$mirror" bash "artifacts/v$version/install-web.sh" --version "v$version"
```

Continue from server setup in [Get started](getting-started.md#install-on-linux). See the [web client development guide](../clients/web/README.md) for a standalone build and browser checks.

## Web UI development with Air

Install Go (at least the version in `clients/web/go.mod`) and Air. The maintained configuration is qualified with Air 1.67.5:

```sh
go install github.com/air-verse/air@v1.67.5
export PATH="$(go env GOPATH)/bin:$PATH"
cd clients/web
air
```

Open the **private launch link printed by Orux Web** in your local browser, or paste it into VS Code's shared browser and share that page with the coding agent. Authenticate once; keep Air running. Go, HTML, CSS, JavaScript (including `.mjs`), JSON and SVG edits trigger a debounced rebuild and restart, then an automatic full-page reload. Unsaved UI edits may be lost on reload. Build failures stop the old binary; fix the error to resume. Ctrl+C stops Air and removes its temporary build directory.

Air's built-in proxy is intentionally disabled: in 1.67.5 it listens on all interfaces, adds wildcard CORS and injects inline JavaScript incompatible with Orux's CSP. Its [proxy implementation](https://github.com/air-verse/air/blob/v1.67.5/runner/proxy.go) also rewrites upstream Host to `localhost:7332` while preserving the browser's Origin (`http://127.0.0.1:8090`); both conflict with Orux's exact boundary checks. Instead, Orux uses a small authenticated same-origin EventSource to detect process restarts. Use `http://127.0.0.1:7332`, **not port 8090**. No proxy, forwarded-header trust, extra origin or CSP exception is needed. Do not enable Air's proxy or expose the listener through a public tunnel.

Without Air, run `go run . --dev --no-browser --port 7332`. Development mode is opt-in and clearly announced at startup. Its random secret lives in `$XDG_CONFIG_HOME/orux-web/development/secret` (default `~/.config/orux-web/development/secret`), under a 0700 directory with a 0600 single-link file owned by your account. Only the browser session and CSRF state persist; launch tickets remain fresh and single-use. Production browser authentication never reads this secret. Saved connections retain their API tokens across restarts.

To reset development authentication, stop Air, run this from `clients/web`, then start Air again and open its new private link:

```sh
go run . --dev --reset-dev-auth
air
```

Troubleshooting:

- **Port in use / another web client using this configuration:** stop the other instance. To use another port, change `--port` in `.air.toml` and open the newly printed link; the reload stream uses that same origin. To isolate saved connections as well, start Air with a separate `XDG_CONFIG_HOME`.
- **Private-link prompt:** open the latest launch link, not a previously consumed ticket. Use the exact printed `127.0.0.1` address, not `localhost`. After resetting authentication or switching to production mode, authenticate again.
- **Unsafe/corrupt development state:** startup fails closed, including reset. Stop Air, inspect the printed state path, ownership and permissions. For corrupt state, remove only that development `secret` file after confirming it is your regular, single-link file; do not remove server credentials or weaken their permissions.
- **No reload:** confirm `DEVELOPMENT MODE` appears, the build succeeded, and the shared page is still open at the printed origin. Reopen the current private link if the browser session was cleared. Normal production launches intentionally have no reload stream.

Qualification from `clients/web`: run `go test ./...`, then `uv run --script tests/development_browser.py ./orux-web` against a freshly built binary for restart/reset and production-isolation checks, and `uv run --script tests/air_browser.py` (with Air on `PATH` and port 7332 free) to drive real Air through Go, template, CSS and `.mjs` edits, a failed build and recovery on a temporary copy of the client. The existing `tests/browser.py` also accepts `--dev` to run its server, API, authoring, approval and live-execution journeys in development mode. Expected EventSource disconnect/reconnect messages may appear in browser DevTools while Air restarts; they are not CSP failures.

## Publish a release

Merge a pull request with the **Release** label into `main` to start a release build.
Use a branch in this repository. GitHub gives fork pull requests a read-only token, so Orux skips those releases.
Weekly and manual runs of **Framework qualification** run all checks without publishing.

1. Set the numeric `Version` in `Directory.Build.props` to a version newer than every stable release tag.
2. Add `docs/releases/vX.Y.Z.md` and update the [release index](releases/README.md).
3. Apply the **Release** label to the pull request.
4. Merge the pull request into `main`.

The workflow checks the version and notes before building.
It verifies both installers and all six Linux archives after the server, package, web and browser checks pass.
GitHub creates the release and tag at the merge commit.
If an upload fails, inspect the release drafts before retrying. Never move a published tag.

## Development state

Incompatible pre-release databases and workflow formats require new development state. Stop the server, preserve the original directory and select a fresh private `ORUX_STATE` directory. Keep the old binaries with their paired databases for inspection. Recreate or republish old untyped or pre-Context activity definitions as explicit typed workflows. For installed systems, follow [development setup](administration.md#start-with-current-development-state).

### Native completion delivery

The single-host runtime uses Elsa's distributed bookmark queue worker with no processing throttle. Native bounded wake signals, durable queue storage, workflow/queue locks and periodic recovery remain active. `ORUX_BOOKMARK_THROTTLE_MS` accepts 0–500 (default 0) for controlled diagnostics or rollback. It is a processing throttle, not an idle polling interval. The production default is zero; do not change durability boundaries to reduce latency.

## Performance workloads

Cylon `concept:engineering/performance` lists the maintained reproduction scripts. Run them with Release builds and record the environment alongside measurements.

### Operational qualification

Manual and Monday CI runs download the checked server archives from the framework job.
The native job requires an ARM64 Linux runner. The operational job uses Ubuntu 24.04 x64.
Both require Python 3.12 with websocket-client 1.9.0, Bash, Python inside MXC and working Bubblewrap isolation.
Use a disposable Linux runner with two or more CPUs, 4 GiB available memory and 4 GiB free disk.
Keep space available in the temporary directory for extraction, MXC and retained history.
Use the same version of the source and archives.

Run these commands from the repository root after the ordinary qualification build.

```sh
./scripts/qualify.sh native
./scripts/qualify.sh operational
```

The native command selects the local architecture. CI checks the runner architecture first.
The packaged Service resumes a bookmark after a hard stop. The packaged AI server runs the existing MXC suite.
This includes delegated access, cancellation and interrupted process receipts.
Only a successful native ARM64 run qualifies ARM64. Cross-publication and x64 runs provide no ARM64 execution evidence.

The operational command runs these additional checks.

- A separate SQLite writer blocks admission for half a second. After release, the same key must return one run.
  A full 32 MiB tmpfs must produce `storage_full` without a new run.
  The test checks both databases, prior results, an unrelated bookmark and fresh work after restart.
  Local runs require unprivileged user and mount namespaces. Hosted CI mounts only the disposable volume with sudo.
  A second test holds the writer lock while an MXC process records an external effect.
  The test kills the server before the result can commit.
  Recovery must retain one effect, an unsettled receipt and the checkout. An unrelated workflow must still complete.
  These checks cannot simulate physical media damage.
- A deterministic workflow must return an 800,000-character Context before and after memory pressure.
  The test limits the disposable server to a 16 MiB managed heap during admission.
  This budget permits startup but prevents allocation for the valid request on the reference runtime.
  The test requires a connection failure within the 20-second socket timeout and an allocation failure in the log.
  Recovery must preserve earlier results and show no partial admission.
  Recheck the budget after runtime changes. This exercises neither kernel OOM selection nor limits on native allocations.
- The endurance workload repeats a nested fixture inference and an MXC command in two persistent sessions for 900 seconds.
  Each five-cycle batch must retain exactly 15 additional runs and five process results.
  No child process, held checkout, open tool call or unsettled inference attempt may remain at sampling.
  The first batch warms the runtime. Allow another 256 MiB RSS, 32 descriptors, four sockets and four database handles.
  Peak RSS must stay within 1 GiB. These margins allow runtime initialization and connection pooling on the minimum runner.
  Allow 8 MiB for page allocation steps plus 64 KiB per cycle across both databases.
  The per-cycle allowance covers roughly three times the observed history growth.
  This separates retained history from fixed process budgets. WAL sizes remain diagnostic.
  Samples count server file handles and direct children. They cannot count logical pooled connections or detect every detached descendant.
  Fifteen minutes exercises repeated checkpoints within the 45-minute job. Shorter runs cannot exclude slow leaks.
  Use `ORUX_SOAK_SECONDS=30 ./scripts/qualify.sh operational` for diagnosis only.

#### Performance limits

Use the packaged Release hosts with fresh databases, one execution slot and the offline fixture.
The following rounded limits allow about 50 percent above the initial x64 reference values.
They detect large changes in work or storage without depending on runner speed.

| Workload | Measure | Reference | Maximum |
| --- | --- | ---: | ---: |
| Context, 50 runs | Largest native checkpoint in bytes | 10,803 | 16,384 |
| Queue, zero throttle | Median write calls excluding each first run | 389 | 600 |
| Sequential and parallel construction | Largest native checkpoint in bytes | 5,263 | 8,192 |
| Execution records, eight runs per case | Largest combined SQLite allocation in bytes | 2,347,008 | 3,670,016 |

The queue probe reads Linux process counters. Write calls and allocated pages cannot establish physical write volume.
Keep elapsed times for investigation. Shared runners cannot provide stable latency thresholds.
Inspect the architecture-specific CI artifact or `artifacts/operational/` for logs and JSON samples.
Compare equivalent cases on the same runner image before changing a limit.

## Verify brain execution profiles

Use a disposable Linux development account with Bash, Python 3 and the [MXC prerequisites](administration.md#linux-sandbox-packages).
Build the Debug solution first.
Run the scripted scenario with both command backends.

```sh
python3 tests/brain_profiles.py --require-sandbox
```

The test runs native commands and network-disabled MXC commands with temporary data.
It interrupts a real command and checks its receipt after restart.

For a separate live evaluation, supply an authorised `ORUX_TESTING_OPENAI_KEY` through the process environment.
Run `python3 tests/brain_profile_evaluation.py`.
This sends synthetic messages to OpenAI and permits only the exact command `python3 total.py`.
The harness uses GPT-6-Luna with low reasoning, a 768-token output cap and the provider's default temperature.
It uses the Responses API for tool turns because Chat Completions rejects this combination.
Each profile gets three trials. The report separates command execution, settlement and exact answer matching.

### Compare Responses cache policies on Host

Build the Debug AI host. Run `python3 tests/cache_boundaries.py` for the offline wire checks.
Follow the [dedicated account setup](#reproduce-developer-continuity-on-host) on each runner before paid inference.
Use a matrix with models `gpt-6-luna` and `gpt-6-sol` and policies `implicit` and `stable`.
Set `MODEL` and `POLICY` from the matrix in the live step.

```sh
python3 tests/developer_continuity.py --model "$MODEL" --unprompted --discovery --cache "$POLICY"
```

The loopback relay forwards the production request and observes shell proposals without blocking them.
For verification and failed or uncertain turns, inspect the `TURN` record.
It includes recognised status codes, tool settlement flags, process exit codes and a process error flag.
Unknown reason codes appear as `other`. The trace omits free text, arguments, output and working directories.
Verification requires a settled shell receipt, a zero exit without a process error and the expected answer.
Each run starts with an empty local database. Check the first reported read count before calling it a cold start.
Compare subsequent reads with prefix changes and task outcomes. Missing write counts remain unknown.

### Test long-lived operation and model replacement

Build the Debug AI service on a disposable Ubuntu runner. Install websocket-client and the Ubuntu libfaketime package.
Use a non-root Linux account. The scripted test advances only the child service clock.

```sh
python3 tests/long_lived.py
python3 tests/memory_graph.py
```

The [four-week test](../tests/long_lived.py) uses temporary Host workspaces and databases.
It injects a SQLite abort during graph projection on the edited installation.
It also checks a weekly reset, interleaved projects, a delayed obligation, duplicate submission, upgrade and rollback.
Keep production data out of this test.

For live comparisons, use the dedicated Host preparation above on four separate runners.
Configure both models before starting the review. The test changes the foreground workflow while the review awaits approval.
It keeps the installed profiles and the Discovery workflow intact. Changing an installed profile can invalidate pending work.

```sh
python3 tests/developer_continuity.py --model gpt-6-luna --handoff gpt-6-sol --unprompted --discovery --cache implicit
python3 tests/handoff_metrics.py summary.json
```

Reverse the two model IDs for the other direction.
Reproduce historical controls using the matching revision from the [research log](brain-research.md) in a separate workspace.
The scorer reports total provider milliseconds and simulated micro-GBP using the fixture-1 rates.
It prices all input once, including cached input. These figures cannot establish the provider invoice or end-to-end latency.

### Check recovery and learning

Build the Debug AI host before running these tests on a non-root Linux account.

```sh
python3 tests/brain_recovery.py
python3 tests/forecast_reviews.py
python3 tests/experience.py
python3 tests/learning_loop.py
python3 tests/autonomous.py
```

The last two tests run native Host and offline Sandbox commands.
Each test chooses a random local profile for a synthetic package installer.
A wrong choice fails and the process output identifies the required setting.
The test checks timestamps, source IDs, document revisions and the first action after retirement and restart.
A clean installation receives the same job.
The test then checks revision after the installation requirement changes.

After packaging on Linux x64, run `bash tests/brain_host_accounts.sh`.
Rootless Podman builds a disposable Ubuntu image with sudo.
The image build requires package downloads.
The test disables networking before it checks separate service and execution accounts.

For live judgement, supply `ORUX_TESTING_OPENAI_KEY` as above.
Use the workflow for a dedicated Host account.
It sets `ORUX_TEST_DEDICATED_HOST=1` after preparing the runner for separate execution.
Local Host commands use the current account. Use a disposable machine without access to private data.
Run `python3 tests/autonomous.py --live` to test the supplied coordinator with three trials per profile.
The agent receives a package job and the permitted command syntax.
The test supplies no preferred cognitive sequence.
Check each stage separately. A successful retry does not demonstrate learning.
The test retires remaining contexts before restart.
It checks the first action after a second restart with the revised requirement.
The clean installation provides a control for the original requirement.
The output includes synthetic document payloads, receipt IDs, model usage and tool counts.
Each proposal records its inference request number and later requests that received its result.
A search proposed alongside a command cannot inform that command.
Check `available` and `retrieved` separately.
The latter requires delivery to the request that proposed the first command.
The comparison check requires structured citations from two documents and both incidents.
An Encode proposal can cite retrieved evidence directly.
The `consolidateRequested` flag separately records whether the agent asked for a comparison.
Keep these results private. Use only a disposable installation.
The CLI returns failure for incomplete trials, including provider errors.

Run `python3 tests/learning_loop.py --live` for the earlier sequential workflow with an explicit forecast requirement.
Add `--explicit-command` to name the executable in the task without specifying the correct setting.
Both use the same Luna settings as the command evaluation.
The harness rejects commands outside its restricted fixture syntax.
Review rejected commands, forecast timing, corrections, learned sources and control results separately.
Check whether the relevant fact reached the agent before its first command.
A failed command after successful retrieval indicates an application failure.
A failed check returns a nonzero exit code.

## Evaluate model judgement

Run the scripted checks first. They use the running service, synthetic messages and a local fixture for embeddings.

```sh
python3 tests/brain_evaluation.py --scripted
```

The scripted checks verify evidence delivery, correction and recovery from failed optional reflection.
The policy case tests document priority with space for one source.
The judgement cases give the model both candidates and an unrelated semantic match.
They vary the storage category and ranking order independently.

For live checks, start an authorised local OpenAI-compatible model server.
Set `MODEL` to the authorised model name. The harness forwards the activity messages to the loopback address.
It requests temperature zero, no reasoning effort and up to 256 output tokens.

```sh
python3 tests/brain_evaluation.py --model "$MODEL" --port 11434 --repeat 2
```

For an authorised OpenAI evaluation, supply `ORUX_TESTING_OPENAI_KEY` through the process environment.
The explicit `--openai` option sends only synthetic evaluation requests to `api.openai.com`.
The local simulator never receives the credential.
The default probe uses 256 completion tokens, temperature zero and no reasoning effort.
Use `--effort low` to compare 768 completion tokens and low effort with the provider’s default temperature.

```sh
python3 tests/brain_evaluation.py --openai --model gpt-6-luna --repeat 2
python3 tests/brain_evaluation.py --openai --model gpt-6-luna --effort low --repeat 2
```

Live checks use the model for attention, replies, evidence selection and prediction judgements.
Prediction checks use scripted setup and deliberately fail any optional reflection.
The policy case always uses a scripted reply.
Each case uses a separate temporary installation.
The command reports each stage, correction count and first failure.
It exits unsuccessfully if any check fails. Model answers can vary between runs.

Use `--case subjects` to isolate continuity or `--case unexpected_success` to check prediction evaluation.
Add `--diagnostics` to inspect synthetic evidence, source identifiers, rankings, public completions, parsed results and stored outcomes.
The trace excludes system instructions, authentication headers and provider metadata.
Use synthetic data only. Keep diagnostic traces private.

## Check delayed learning

Run these checks as a non-root Linux user with MXC available for Sandbox.
Each check creates temporary installations and uses real commands.

```sh
python3 tests/weekly.py
python3 tests/operating.py
# Optional on Linux with Host access. This uses a scripted provider.
python3 tests/execution_pressure.py --long-build
python3 tests/execution_pressure.py
python3 tests/discovery.py
python3 tests/explore.py
python3 tests/brain_resources.py
python3 tests/delayed_learning.py --profile host
python3 tests/delayed_learning.py --profile sandbox
```

For authorised paid trials, set `ORUX_TESTING_OPENAI_KEY` through a protected environment.
Use the three profiles of the experiment separately for Host and Sandbox.
Append `--live --repetition 1 --scenario independent` for the original wording.
Use `--live --repetition 2 --scenario shared` for the same installation across jobs.
Use `--live --repetition 3 --scenario isolated` to remove foreground learning tools in the test graph.
Only the isolated configuration changes the published tool list.
The clean control always uses the same configuration as its matching trial.
A single run per condition cannot estimate model variability.
The harness uses the original simulator window and a 64-request hourly Discovery throttle.
Inspect `capacity` for unfinished work. A throttle does not establish a learning failure.
Both layers default to gpt-6-luna with low effort, 768 completion tokens and provider-default temperature.
Keep the synthetic JSON traces private. They include public tool arguments.
Check the first failed stage before interpreting a result.
A foreground write prevents isolation of delayed learning. A successful retry does not establish first-attempt use.
Inspect each event at the first Shell proposal.
The `reminders` list reports IDs, revisions and whether each cue contains the required profile.
The `primed` flag records a matching cue in that request.
The `retrieved` flag retains the historical tool-result check. An Attend result can contain a reminder.
The `delivered` flag accepts either route. Compare `applied` separately with the clean control.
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
