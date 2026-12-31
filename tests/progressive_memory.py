"""Verify progressive delivery, reference handling, restart and compacted history."""
from pathlib import Path
import tempfile

from retrieval_maintenance import exercise


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        exercise(Path(folder), progressive=True)
