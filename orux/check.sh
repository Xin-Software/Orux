#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
uv sync --locked --no-editable --reinstall-package orux --python 3.12
.venv/bin/ruff check src tests
.venv/bin/pyright
.venv/bin/pyright --pythonplatform Windows
.venv/bin/pytest
