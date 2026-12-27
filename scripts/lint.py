#!/usr/bin/env python3
"""Run the repository checks from the pinned Xin.Libs submodule."""

from pathlib import Path
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[1]
PROFILE = ROOT / "libs/Xin.Libs/lint"
if not (PROFILE / "standalone/lint.py").is_file():
    raise SystemExit("Run git submodule update --init libs/Xin.Libs before linting.")

sys.path[:0] = [str(PROFILE), str(ROOT)]
from standalone import lint, quality


if __name__ == "__main__":
    try:
        raise SystemExit(lint.main(ROOT))
    except subprocess.CalledProcessError as error:
        raise SystemExit(error.returncode) from None
