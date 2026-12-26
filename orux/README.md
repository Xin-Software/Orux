# Orux Python library

Use Python 3.12 or later. The package needs only the standard library.
Orux bundles it with each host. Shell supplies the launch context.

Run `python -m orux --help` for an overview.
Use Python help to inspect parameters, limits, exceptions and examples.

```python
from orux import filesystem as fs

help(fs.search_text)
try:
    for match in fs.search_text("TODO", "*.py"):
        print(match)
except fs.SearchIncomplete as error:
    print("Partial results", error)
```

Inside Shell, use `import orux` and `orux.runtime()["workingDirectory"]`
to inspect the initial directory. The launch snapshot grants no authority.
Use assigned callables for workflows. The operating system enforces access.
Coordinate concurrent writes yourself. Atomic replacement cannot prevent lost updates.

## Brain commands

During an authorised brain command, call `orux.request("work", offset=0)` for current task status.
Use `orux.request("workflows")` to discover approved revisions and input contracts.
Offsets count eligible workflows. Read pages of eight until you receive a shorter page.
Use `orux.request("work", parent=run_id, key="job1")` to recover the original admission receipt.
The [brain command examples](../docs/environments.md#delegate-from-shell) show equivalent CLI commands.
A delegation receipt confirms acceptance. Check task status separately.
Use [predict](../docs/commitments.md#forecast-a-command-or-a-delegated-task) before an action to record a forecast.
The [scoped prediction schema](../docs/rpc.schema.json#/$defs/CommandPrediction) lists its fields.

## Development

Install uv 0.13.1 and Node.js for Pyright.
Run these commands from this directory on Linux.

```sh
./check.sh
uv build
.venv/bin/python -m orux --help
```

The check installs the package from source into a local virtual environment.
It uses the locked development dependencies for Ruff, Pyright and pytest.
The build writes a wheel and source archive to `dist/`.
