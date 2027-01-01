"""Exercise the opt-in context on isolated scripted Host installations."""
from pathlib import Path
import tempfile

from native_graph_smoke import TestReader, exchange, service, ROLE


def check(root):
    meter = TestReader(False)

    def host(fresh=False, window=32768):
        return service(root, "host", meter, fresh, template=None, role=ROLE,
                       window=window, index_policy="native-graph", graph_context=True)

    with host(True) as (api, work):
        for i in range(24):
            meter.begin("script", "foreground")
            text = f"Ticket {i} " + "record the previous release value " * 10
            assert exchange(api, work, meter, f"seed-{i}", "work", text) == "OK"
    with host() as (api, work):
        meter.begin("script", "foreground")
        assert exchange(api, work, meter, "resume", "work", "Continue") == "OK"
        recent = meter.views[0]["experience"]["recent"]
        assert len(recent) == 24 and recent[0]["memoryId"] == "m1"
        assert all(t["reply"] == "OK" and "tools" in t for t in recent)
    with host(window=4096) as (api, work):
        meter.begin("script", "foreground")
        meter.script = [("read_memory", {"ids": ["m1"]})]
        assert exchange(api, work, meter, "pressure", "work", "Check ticket 0") == "OK"
        view = meter.views[0]["experience"]
        assert view["compacted"]["count"] + len(view.get("recent", [])) == 25
        assert view["compacted"]["memories"]
        assert "Ticket 0" in meter.results[0]["documents"][0]["content"]
    with host() as (api, work):
        meter.begin("script", "foreground")
        meter.script = None
        assert exchange(api, work, meter, "reset", "other", "New task") == "OK"
        assert not meter.views[0]["experience"]["recent"]
    print("Immediate history, pressure, recovery and conversation isolation passed")


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        check(Path(folder))
