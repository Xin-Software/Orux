"""Exercise the policy independently of model behaviour."""
import tempfile
from pathlib import Path
from context_memory import Archive, context_view, size
from context_cases import cases


def check(root):
    path = root/"db"
    db = Archive(path)
    for i in range(10):
        db.save("a", "work", "fact "+str(i), "input", str(i), [{"output": "abc"}], "done")
    assert len(db.context("a", "work", 4096)["recent"]) == 10
    assert not db.index("fact", range(1,11))
    small = db.context("a", "work", 400)
    assert size(small) <= 400 and 0 < len(small["recent"]) < 10
    assert all(x["tools"] == [{"output":"abc"}] for x in small["recent"])
    assert not db.context("a", "other", 4096)["recent"]
    assert not db.context("a", "work", 4096)["recent"]
    db.save("b", "new", "revision", "current", "changed", [], "ok", [("supersedes", "fact 0")])
    db = Archive(path)
    assert db.read(1)["links"][0]["direction"] == "incoming"
    assert db.search("revision")[0]["links"][0]["id"] == 1
    assert db.read(1)["tools"][0]["output"] == "abc"
    assert "links" not in db.read(1, False)
    assert db.read(900).get("error")
    index = context_view(db,"linked","c","y","revision",4096)
    assert index["memoryIndex"] == [dict(id=11,title="revision",description="current")]
    assert not index["recent"]
    assert len(list(cases(301))) == 21


def check_sequences(root):
    for arm in ("managed", "retained", "passive", "index", "linked", "full"):
        db = Archive(root/arm)
        for t in cases(301):
            view = context_view(db, arm, t.thread, t.topic, t.message, 4096)
            if t.kind == "delayed":
                assert len(view["recent"]) == 9
                assert "inspect_once" in str(view["recent"][3]["tools"])
            if t.kind in ("pressure", "switch"):
                assert bool(view["recent"]) == (arm == "managed")
            if t.kind in ("reset", "linked"):
                assert not view["recent"]
            if t.kind == "linked" and arm == "linked":
                assert [r["id"] for r in view["memoryIndex"]] == [20]
                source = db.read(20)
                assert t.expected not in str(source)
                assert t.expected in db.read(source["links"][0]["id"])["message"]
            if arm in ("passive","retained","managed"):
                assert "memoryIndex" not in view and "memories" not in view
            db.save(t.thread, "" if arm == "managed" else t.topic, t.title, t.description,
                    t.message, [dict(name="inspect_once", result=t.fixture)] if t.fixture else [],
                    t.expected, t.references)


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as directory:
        check(Path(directory))
        check_sequences(Path(directory))
