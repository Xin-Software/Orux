"""Exercise the standalone library on real files."""

import os
from pathlib import Path

import pytest

from orux import filesystem as files


@pytest.fixture(autouse=True)
def workspace(tmp_path: Path, monkeypatch: pytest.MonkeyPatch) -> None:
    """Keep every operation inside the test directory."""
    monkeypatch.chdir(tmp_path)


def test_mutation() -> None:
    """Validate exact content before publishing a replacement."""
    files.create_file("a.txt", "aaa\r\nλ")
    with pytest.raises(FileExistsError):
        files.create_file("a.txt", "overwrite")
    with pytest.raises(ValueError, match="workspace_patch_conflict"):
        files.patch_file("a.txt", "aa", "b")
    files.patch_file("a.txt", "λ", "β")
    assert files.read_file("a.txt") == "aaa\r\nβ"
    with pytest.raises(ValueError):
        files.read_file("a.txt", 2)
    with pytest.raises(ValueError):
        files.create_file("../unavailable", "")
    Path("link").symlink_to("a.txt")
    with pytest.raises(ValueError):
        files.read_file("link")


def test_partial_search() -> None:
    """Keep useful matches when binary or oversized files occur."""
    Path("large").write_bytes(b"x" * ((1 << 20) + 1))
    Path("binary").write_bytes(b"hit\0")
    Path("bad").write_bytes(b"\xff")
    Path("nested").mkdir()
    Path("nested/useful").write_text("hit")
    hits: list[str] = []
    with pytest.raises(files.SearchIncomplete):
        hits.extend(files.search_text("hit"))
    assert hits == ["nested/useful:1: hit"]
    assert list(files.search_text("hit", "useful", budget=3)) == hits
    for options in ({"entries": 1}, {"budget": 2}):
        with pytest.raises(files.SearchIncomplete):
            list(files.search_text("hit", **options))
    for options in ({"limit": 0}, {"budget": -1}, {"entries": False}):
        with pytest.raises(ValueError):
            list(files.search_text("hit", **options))


def test_unreadable_directory() -> None:
    """Warn by default and report incomplete traversal in strict mode."""
    files.create_file("a.txt", "aaa\r\nβ")
    directory = Path("lost+found")
    directory.mkdir(mode=0)
    try:
        if os.access(directory, os.R_OK):
            pytest.skip("The current user can read mode-zero directories")
        with pytest.warns(RuntimeWarning):
            assert list(files.search_files("*.txt")) == ["a.txt"]
        with pytest.warns(RuntimeWarning):
            assert list(files.search_text("β")) == ["a.txt:2: β"]
        with pytest.raises(files.SearchIncomplete):
            list(files.search_text("β", strict=True))
    finally:
        directory.chmod(0o700)
