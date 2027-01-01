"""Measure SQLite page allocation separately from transcript payload size."""
from contextlib import closing
from pathlib import Path
import sqlite3
import tempfile

from scale_host import Meter, ROLE, exchange, emit, inventory, service, stream


def measure(root):
    state = root / "state"
    meter = Meter(False)
    history = list(stream(501))
    previous = 0
    for point in (0, 24, 144, 288):
        meter.begin("script", "foreground")
        with service(root, "host", meter, point == 0, template=None, role=ROLE, window=32768,
                     experience_bytes=16384, discovery_window=24, memory="experience",
                     index_policy="focused") as (api, work):
            for i in range(previous, point):
                text, fixture = history[i]
                meter.begin("script", "foreground", fixture)
                exchange(api, work, meter, f"train-{i}", f"work-{i//24}", text, fixture)
        data = inventory(state)
        assert data["turns"] == point
        with closing(sqlite3.connect(f"file:{state}/orux.db?mode=ro", uri=True)) as db:
            allocation = db.execute("""
                SELECT coalesce(s.tbl_name,p.name) AS parent, sum(pgsize) AS allocated,
                       sum(payload), sum(unused)
                FROM dbstat p LEFT JOIN sqlite_schema s ON s.name=p.name
                GROUP BY parent ORDER BY allocated DESC
            """).fetchall()
            free = db.execute("PRAGMA freelist_count").fetchone()[0]
            page_size = db.execute("PRAGMA page_size").fetchone()[0]
            free_bytes = free*page_size
            assert sum(row[1] for row in allocation)+free_bytes <= data["database"]
            emit(dict(point=point, inventory=data, free=free_bytes, top=allocation[:20]))
        previous = point


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as directory:
        measure(Path(directory))
