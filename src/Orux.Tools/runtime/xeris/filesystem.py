"""UTF-8 operations relative to the current directory. Symlinks are excluded."""

import fnmatch
import os
import stat
import tempfile
import warnings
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


class SearchIncomplete(ValueError):
    """The search omitted possible matches. Earlier results remain valid."""


def _validate(pattern, **limits):
    if not isinstance(pattern, str) or not pattern:
        raise ValueError("expected a filename pattern")
    for name, value in limits.items():
        if type(value) is not int or value <= 0:
            raise ValueError(f"expected positive {name}")


def _walk(pattern: str, entries: int, *, strict: bool) -> Iterator[str]:
    pending = [Path(".")]
    incomplete = False
    while pending:
        directory = pending.pop()
        try:
            with os.scandir(directory) as children:
                for entry in children:
                    entries -= 1
                    if entries < 0:
                        raise SearchIncomplete("tree limit")
                    try:
                        if os.name == "nt" and entry.is_junction():
                            continue
                        if entry.is_dir(follow_symlinks=False):
                            pending.append(Path(entry.path))
                        elif entry.is_file(follow_symlinks=False) and fnmatch.fnmatchcase(
                            entry.name, pattern
                        ):
                            yield Path(entry.path).as_posix()
                    except OSError:
                        incomplete = True
        except OSError:
            if directory == Path("."):
                raise
            incomplete = True
    if incomplete:
        if strict:
            raise SearchIncomplete("unreadable entries")
        warnings.warn("unreadable entries", RuntimeWarning, stacklevel=3)


def search_files(
    pattern: str, limit: int = 4096, *, entries: int = 100000
) -> Iterator[str]:
    """List up to limit files. Warn about unreadable entries."""
    _validate(pattern, limit=limit, entries=entries)
    for name in _walk(pattern, entries, strict=False):
        yield name
        limit -= 1
        if not limit:
            return


def search_text(
    query: str,
    pattern: str = "*",
    limit: int = 128,
    *,
    budget: int = 32 << 20,
    entries: int = 100000,
    strict: bool = False,
) -> Iterator[str]:
    """Yield literal UTF-8 matches. Set strict to fail on unreadable directories."""
    if not isinstance(query, str) or not query:
        raise ValueError("expected a nonempty query")
    _validate(pattern, limit=limit, entries=entries, budget=budget)
    incomplete = False
    for name in _walk(pattern, entries, strict=strict):
        try:
            size = _path(name).stat().st_size
            if size > min(budget, 1 << 20):
                incomplete = True
                continue
            budget -= size
            text = read_file(name, size)
        except UnicodeDecodeError:
            continue
        except (OSError, ValueError):
            incomplete = True
            continue
        if "\0" in text:
            continue
        for line, value in enumerate(text.splitlines(), 1):
            offset = value.find(query)
            if offset >= 0:
                if not limit:
                    raise SearchIncomplete("match limit")
                yield f"{name}:{line}: {value[offset : offset + 100]}"
                limit -= 1
    if incomplete:
        raise SearchIncomplete("unreadable file or search byte limit")
