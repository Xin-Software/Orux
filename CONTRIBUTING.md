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
| Coordinator and workflow wiring | `python3 tests/brain.py` and `python3 tests/brain_management.py` |
| Graph navigation and Discovery | `python3 tests/benchmarks/native_graph_smoke.py` |
| Transaction isolation | `python3 tests/benchmarks/graph_isolation.py` |
| Operator limits or progress | `python3 tests/weekly.py` |

These checks use fixtures. Use live inference to assess model behaviour.
Run only the relevant live scenarios. Keep the test conditions identical when comparing revisions.
Use Host for individual command experiments.
Run the quick scripted suite with `./scripts/qualify.sh quick` to check a complete design change.
Reserve packaging and installation tests for full qualification.
Before merge or release, run `./scripts/qualify.sh` with the Linux Sandbox prerequisites.
Run `bash .github/scripts/qualify-environments.sh` for registered environments and file access.
