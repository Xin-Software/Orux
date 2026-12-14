"""UTF-8 operations relative to the current directory. Symlinks are excluded."""

import fnmatch
import os
import stat
import tempfile
from collections.abc import Iterator
from pathlib import Path


def _path(name: str, directory: bool = False, create: bool = False) -> Path:
    path = Path(".")
    if name == "." and directory:
        return path
    for part in name.split("/"):
        if part in ("", ".", ".."):
            raise ValueError("expected a relative path")
        path /= part
        if path.is_symlink() or (
            os.name == "nt"
            and (
                path.is_junction()
                or "\\" in part
                or ":" in part
                or os.path.isreserved(part)
            )
        ):
            raise ValueError("symlink")
    if not create:
        info = path.stat()
        if not (
            stat.S_ISDIR(info.st_mode)
            if directory
            else stat.S_ISREG(info.st_mode) and info.st_nlink == 1
        ):
            raise ValueError("unsupported file type")
    return path


def list_directory(path: str = ".", limit: int = 64) -> list[str]:
    """List at most limit names without traversing subdirectories."""
    from itertools import islice

    with os.scandir(_path(path, directory=True)) as entries:
        return sorted(e.name for e in islice(entries, limit))


def read_file(path: str, limit: int = 8 << 20) -> str:
    """Read UTF-8 without converting newlines. Reject oversized files."""
    if limit < 0:
        raise ValueError("negative limit")
    with _path(path).open("rb") as stream:
        body = stream.read(limit + 1)
    if len(body) > limit:
        raise ValueError("file too large")
    return body.decode("utf8")


def _write(path: Path, body: bytes, overwrite: bool) -> None:
    fd, tmp = tempfile.mkstemp(dir=path.parent)
    try:
        with os.fdopen(fd, "wb") as stream:
            stream.write(body)
            if overwrite and path.exists() and hasattr(os, "fchmod"):
                os.fchmod(fd, path.stat().st_mode & 0o777)
            stream.flush()
            os.fsync(fd)
        if overwrite:
            os.replace(tmp, path)
        else:
            os.link(tmp, path)
    finally:
        Path(tmp).unlink(missing_ok=True)


def create_file(path: str, text: str, *, overwrite: bool = False) -> None:
    """Create a UTF-8 file atomically. Existing names fail unless overwrite is set."""
    _write(_path(path, create=True), text.encode("utf8"), overwrite)


def patch_file(
    path: str, expected: str, replacement: str, *, limit: int = 8 << 20
) -> None:
    """Replace exactly one nonempty occurrence, rejecting overlapping matches."""
    original = read_file(path, limit)
    if (
        not expected
        or original.find(expected) < 0
        or original.find(expected) != original.rfind(expected)
    ):
        raise ValueError("workspace_patch_conflict")
    result = original.replace(expected, replacement, 1).encode("utf8")
    if len(result) > limit:
        raise ValueError("patched file too large")
    _write(_path(path), result, True)


def search_files(
    pattern: str, limit: int = 4096, *, entries: int = 100000
) -> Iterator[str]:
    """Yield matching regular files with bounded traversal, skipping unreadable subtrees."""
    pending = [Path(".")]
    while pending:
        directory = pending.pop()
        try:
            scan = os.scandir(directory)
        except PermissionError:
            if directory == Path("."):
                raise
            continue
        with scan as children:
            for entry in children:
                entries -= 1
                if entries < 0:
                    raise ValueError("tree limit")
                if entry.is_dir(follow_symlinks=False):
                    pending.append(Path(entry.path))
                elif entry.is_file(follow_symlinks=False) and fnmatch.fnmatchcase(
                    entry.name, pattern
                ):
                    if limit <= 0:
                        return
                    limit -= 1
                    yield str(Path(entry.path))


def search_text(
    query: str,
    pattern: str = "*",
    limit: int = 128,
    *,
    budget: int = 32 << 20,
    entries: int = 100000,
) -> Iterator[str]:
    """Yield file:line:snippet literal matches. Skip binary files and bound bytes scanned."""
    if not query:
        raise ValueError("empty query")
    for name in search_files(pattern, entries, entries=entries):
        size = Path(name).stat().st_size
        if size > budget:
            raise ValueError("search byte limit")
        budget -= size
        try:
            text = read_file(name, min(size, 1 << 20))
        except UnicodeDecodeError:
            continue
        if "\0" in text:
            continue
        for line, value in enumerate(text.splitlines(), 1):
            offset = value.find(query)
            if offset >= 0:
                yield f"{name}:{line}: {value[offset : offset + 100]}"
                limit -= 1
                if limit <= 0:
                    return
