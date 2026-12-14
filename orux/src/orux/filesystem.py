"""UTF-8 operations relative to the current directory. Symlinks are excluded."""

import fnmatch
import os
import stat
import sys
import tempfile
import warnings
from collections.abc import Iterator
from pathlib import Path

__all__ = [
    "SearchIncomplete",
    "list_directory",
    "read_file",
    "create_file",
    "patch_file",
    "search_files",
    "search_text",
]


def _path(name: str, directory: bool = False, create: bool = False) -> Path:
    path = Path(".")
    if name == "." and directory:
        return path
    for part in name.split("/"):
        if part in ("", ".", ".."):
            raise ValueError("expected a relative path")
        path /= part
        if path.is_symlink() or (
            sys.platform == "win32"
            and (
                path.is_junction()
                or "\\" in part
                or ":" in part
                or (
                    os.path.isreserved(part)
                    if sys.version_info >= (3, 13)
                    else path.is_reserved()
                )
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
    """List names without entering subdirectories.

    Args:
        path: Relative directory, or "." for the current directory.
        limit: Maximum number of entries to take in filesystem order.

    Returns:
        The selected names in sorted order, including links.

    Raises:
        ValueError: Invalid path or negative limit.
        OSError: Cannot open or enumerate the directory.

    >>> list_directory(limit=0)
    []
    """
    from itertools import islice

    with os.scandir(_path(path, directory=True)) as entries:
        return sorted(e.name for e in islice(entries, limit))


def read_file(path: str, limit: int = 8 << 20) -> str:
    """Read a UTF-8 file without changing newlines.

    Args:
        path: Relative path to a regular file with one link.
        limit: Maximum bytes to accept. Reads at most one extra byte.

    Returns:
        The complete decoded text.

    Raises:
        ValueError: Invalid path, negative limit, oversized file or invalid UTF-8.
        OSError: Cannot open or read the file.

    >>> create_file("example.txt", "hello")
    >>> read_file("example.txt")
    'hello'
    """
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
            if (
                sys.platform != "win32"
                and overwrite
                and path.exists()
                and hasattr(os, "fchmod")
            ):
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
    """Publish UTF-8 text atomically. Callers coordinate concurrent writes.

    Args:
        path: Relative file name under an existing directory.
        text: Complete contents. No library byte limit applies.
        overwrite: Allow replacement of an existing file.

    Returns:
        None. Writes a temporary file in the destination directory.

    Raises:
        FileExistsError: The name exists and overwrite is false.
        ValueError: Invalid path or text cannot encode as UTF-8.
        OSError: Filesystem operation failed.

    >>> create_file("notes.txt", "first")
    >>> try:
    ...     create_file("notes.txt", "second")
    ... except FileExistsError:
    ...     print(read_file("notes.txt"))
    first
    """
    _write(_path(path, create=True), text.encode("utf8"), overwrite)


def patch_file(
    path: str, expected: str, replacement: str, *, limit: int = 8 << 20
) -> None:
    """Replace a single occurrence atomically. Concurrent writes can be lost.

    Args:
        path: Relative path to a readable and replaceable UTF-8 file.
        expected: Nonempty literal that occurs once, counting overlaps.
        replacement: Literal text to substitute, or "" to delete.
        limit: Maximum bytes for both the original and the new file.

    Returns:
        None. Validates the text before publishing a temporary file.

    Raises:
        ValueError: Invalid file, encoding, size, or missing or ambiguous match.
        OSError: Cannot read or replace the file.

    >>> create_file("draft.txt", "one")
    >>> patch_file("draft.txt", "one", "two")
    >>> read_file("draft.txt")
    'two'
    """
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


def _require_text(value: object, label: str) -> None:
    if not isinstance(value, str) or not value:
        raise ValueError(f"expected {label}")


def _validate(pattern: str, **limits: object) -> None:
    _require_text(pattern, "a filename pattern")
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
                        if sys.platform == "win32" and entry.is_junction():
                            continue
                        if entry.is_dir(follow_symlinks=False):
                            pending.append(Path(entry.path))
                        elif entry.is_file(
                            follow_symlinks=False
                        ) and fnmatch.fnmatchcase(entry.name, pattern):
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
    """Find files recursively without following symlinks.

    Args:
        pattern: Nonempty case-sensitive filename glob, e.g. "*.py".
        limit: Positive result count. Stops silently at this count.
        entries: Positive traversal budget including directories.

    Yields:
        Relative file paths in traversal order. Unreadable entries cause
        a RuntimeWarning at the end of traversal.

    Raises:
        ValueError: Invalid arguments on iteration.
        SearchIncomplete: Traversal exceeded the entry budget.
        OSError: Cannot read the current directory.

    >>> create_file("demo.py", "")
    >>> list(search_files("demo.py"))
    ['demo.py']
    """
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
    r"""Find the first literal match on each line of UTF-8 files.

    Args:
        query: Nonempty case-sensitive text within a line.
        pattern: Nonempty case-sensitive filename glob.
        limit: Positive maximum number of matching lines.
        budget: Positive total bytes for file reads. Skip files over 1 MiB
            or the remaining budget. Ignore invalid UTF-8 and NUL content.
        entries: Positive traversal budget including directories.
        strict: Report unreadable directories as incomplete instead of warning.

    Yields:
        Relative path, one-based line number and up to 100 characters from
        the match. Earlier matches remain valid after SearchIncomplete.

    Raises:
        ValueError: Invalid arguments on iteration.
        SearchIncomplete: Excess matches, exhausted traversal, skipped large
            or unreadable files, or unreadable directories in strict mode.
        OSError: Cannot read the current directory.

    >>> create_file("log.txt", "hit!\nhit!")
    >>> try:
    ...     for result in search_text("hit", "log.txt", limit=1):
    ...         print(result)
    ... except SearchIncomplete:
    ...     print("partial")
    log.txt:1: hit!
    partial
    """
    _require_text(query, "a nonempty query")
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
