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
