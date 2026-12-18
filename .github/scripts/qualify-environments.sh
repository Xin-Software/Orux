#!/usr/bin/env bash
set -euo pipefail
root=$(mktemp -d)
trap 'rm -r -- "$root"' EXIT
mkdir "$root/home" "$root/code"
python3 tests/environments.py "$root/home" "$root/code" "$@"
python3 tests/workflow_files.py "$@"
