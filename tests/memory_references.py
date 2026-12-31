"""Use real settlement and delivery with both reference presentations."""
from pathlib import Path
import tempfile
from retrieval_maintenance import exercise

for policy in ("descriptive", "pointers"):
    with tempfile.TemporaryDirectory() as folder:
        exercise(Path(folder), progressive=True, presentation=policy)
