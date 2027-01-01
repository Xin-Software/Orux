[Documentation](README.md)

# Develop Orux

See [Contributing](../CONTRIBUTING.md) for repository conventions and [engineering architecture](architecture.md) for implementation boundaries.

## Run Orux from source

On Linux, install the .NET SDK from [global.json](../global.json), curl, Go and [Air](#web-ui-development-with-air).
Orux builds the shared results and messaging projects from the pinned Xin.Libs submodule.
Run these commands from the repository root.

```sh
git submodule update --init libs/Xin.Libs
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
See the [benchmark records](../benchmarks/README.md) for reproducible baseline results.

For C# changes, build the AI service, run lint and run the unit tests.

```sh
dotnet build src/Orux.AI
python3 scripts/lint.py
dotnet test tests/Orux.Tests -c Release
```

Install `websocket-client` for Python integration tests. Select relevant checks from this table.

| Change | Focused checks |
| --- | --- |
| Immediate dialogue, pressure and restart | `python3 tests/immediate_context.py` |
| Coordinator and workflow wiring | `python3 tests/brain.py` and `python3 tests/brain_management.py` |
| Graph navigation and Discovery | `python3 tests/benchmarks/native_graph_smoke.py` |
| Transaction isolation | `python3 tests/benchmarks/graph_isolation.py` |
| Operator limits or progress | `python3 tests/weekly.py` |

These checks use fixtures. Use live inference to assess model behaviour.
Run only the relevant live scenarios. Keep the test conditions identical when comparing revisions.
Use Host for individual command experiments.
Run the [quick scripted suite](#choose-a-scripted-test-suite) to check a complete design change.
Reserve packaging and installation tests for full qualification.
Before merge or release, run `./scripts/qualify.sh` with the Linux Sandbox prerequisites.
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

## Choose a scripted test suite

| When | Local command | GitHub Actions workflow |
|---|---|---|
| During design changes | `./scripts/qualify.sh quick` | **Quick scripted checks** |
| After several iterations and before merging | `./scripts/qualify.sh full` | **Framework qualification** with `openai_model` set to `scripted` |

Both suites use scripted inference. Neither needs an API key.
Use a non-root Linux account with the Sandbox prerequisites to exercise both Host and Sandbox.
Run lint separately for C# changes.

**Quick** builds Debug and runs all .NET unit tests.
It checks publication, loops, brain activation, conversation history, pressure and restart.
It also tests graph navigation and Discovery on Linux Host.
Use focused tests from the table above for areas outside this selection.

**Full** includes the quick scenarios, Release tests, pressure, restart, graph access, packaging and installation.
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

The full workflow runs the same script. It restores centrally pinned packages, builds Debug and Release, runs the .NET tests, qualifies workflow restarts and child delivery and exercises Microsoft Agent Framework with an offline provider. It then exercises both service profiles, workflow invocation and authoring, independent module activities and provider sessions, checks formatting and assembles the archives. Set `ORUX_NATIVE_SHELL_TEST=1` to require MXC execution on Linux. Run `bash .github/scripts/qualify-environments.sh` for isolation and recovery checks.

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

The single-host runtime stores background receipts and workflow checkpoints in orux.db. Run `python3 tests/workflow_background.py` after a Debug build to exercise cancellation, crash recovery and duplicate delivery.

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

### Check recovery

Run `python3 tests/brain_recovery.py` on a non-root Linux account.

After packaging on Linux x64, run `bash tests/brain_host_accounts.sh`.
Rootless Podman builds a disposable Ubuntu image with sudo.
The image build requires package downloads.
The test disables networking before it checks separate service and execution accounts.

For historical benchmark configurations, use the source revision recorded with each result.
The current coordinator uses the [native graph](architecture/native-navigation.md).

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
