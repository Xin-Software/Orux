"""Inspect allocation and WAL length without creating a missing database."""
from contextlib import closing
import sqlite3
from pathlib import Path


def reader(path):
    return closing(sqlite3.connect(path.resolve().as_uri() + "?mode=ro", uri=True))


def allocation(db, path):
    pages = db.execute("pragma page_count").fetchone()[0]
    size = db.execute("pragma page_size").fetchone()[0]
    try:
        wal = Path(str(path) + "-wal").stat().st_size
    except FileNotFoundError:
        wal = 0
    return pages * size, wal
