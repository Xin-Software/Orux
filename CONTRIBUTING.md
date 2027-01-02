# Contributing to Orux

Use [the local launcher](scripts/run-local.sh) to run a development build.
Run `./scripts/qualify.sh` for full qualification.
Use [the packaging script](scripts/package-release.sh) to build release archives.

Production code lives in `src/`, the web client in `clients/web/`, application tests in `tests/` and independent framework probes in `tests/qualification/`.

See [Coding standards](CODING_STANDARDS.md) for C# rules and the local lint command.

## Documentation

- Describe user-facing behaviour in the [Orux documentation](docs/README.md).
- Keep durable implementation knowledge in Cylon under `concept:engineering/overview`.
- Verify implementation details in source code and track outstanding work in GitHub issues.

Retrieve `concept:engineering/architecture/overview` before changing execution, persistence, module or resource boundaries.

## Iterate on the brain

During research on `feature/brain`, run the checks that exercise the change.
Use a disposable Linux runner with a non-root Host account for commands.
See the [benchmark records](benchmarks/README.md) for reproducible baseline results.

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
| Coordinator and workflow wiring | `python3 tests/brain.py` and `python3 tests/brain_recovery.py` |
| Git checkpoints and the packaged skill | `python3 tests/brain_management.py` |
| Document API and explicit recall | `python3 tests/documents.py` and `python3 tests/documents.py --recall` |
| Graph navigation and Discovery | `python3 tests/benchmarks/native_graph_smoke.py` and `python3 tests/benchmarks/unified_smoke.py` |
| Transaction isolation | `python3 tests/benchmarks/graph_isolation.py` |
| Operator limits or progress | `python3 tests/weekly.py` |

These checks use fixtures. Use live inference to assess model behaviour.
Run only the relevant live scenarios. Keep the test conditions identical when comparing revisions.
Use Host for individual command experiments.
Run the quick scripted suite with `./scripts/qualify.sh quick` to check a complete design change.
Reserve packaging and installation tests for full qualification.
Before merge or release, run `./scripts/qualify.sh` with the Linux Sandbox prerequisites.
Full qualification includes registered environments and file access.

## Scripted qualification

Pull requests to `dev` and `main` run quick checks.
Each push to `dev` runs full scripted qualification.
Use a non-root Linux account for Host checks and a systemd user manager for installation tests.
Quick checks omit the Host graph tests on unsupported systems.
Full qualification requires these checks.

The runner prints a results table and adds it to the GitHub Actions job summary.
Independent checks continue after failures.
A failed prerequisite blocks its dependent checks.
Any failure or blocked check fails the full run.
The runner uses fixtures and requires no paid inference credentials.

Use `bash .github/scripts/qualify-environments.sh` to repeat only the environment checks.
The release workflow also tests packaged servers, Windows and web clients.
Publication requires all four areas to pass.

## Graph and context qualification

Full qualification runs the same five graph scenarios with scripted replies on Host and Sandbox.
Use `python3 tests/graph_qualification.py --profile host` for a focused run.
Use `python3 tests/context_cost.py` to check input growth with a fixed conversation.

The context test uses Orux section estimates and captured message bytes.
It checks stable prefixes, repeated reads, empty searches, pressure reduction and the next user turn.
These estimates exclude provider-specific billing and discounts.
Review the request changes before adjusting a budget.

Use the **Graph qualification** workflow for paid evaluation.
Each profile must pass its scripted checks before the workflow supplies credentials.
The evaluator seeds eight synthetic exchanges without paid inference.
Discovery must persist the dispatch rule.
A fresh conversation must retrieve a locker code.
The application check requires evidence from the learned rule and a correctly formatted label.
A later conversation must apply a correction.
Two connected turns must retrieve and combine two seals.
The evaluator limits foreground tools to graph navigation and Discovery tools to recall and encoding.
These tests measure graph behaviour. Use the separate execution checks for shell operations.

Each profile records one result per scenario and request usage for each phase.
The two seal turns have separate metrics.
Any missing phase, missing usage, failed scenario or invalid report fails the run.
Use repeated runs for comparisons of model quality.
