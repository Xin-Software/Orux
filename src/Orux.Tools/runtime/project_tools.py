"""Fixed entry for independently assigned operations. Always launched with -ISB."""

from orux import filesystem as fs


def dispatch(tool, args):
    if tool == "load_files":
        return load_files(**args)
    if tool == "workspace_list":
        names = fs.list_directory(args["path"], 65)
        return {"entries": names[:64], "truncated": len(names) > 64}
    if tool == "workspace_read":
        start, count = args["start"], args["count"]
        if (
            type(start) is not int
            or type(count) is not int
            or start < 1
            or not 1 <= count <= 64
        ):
            raise ValueError("invalid_line_range")
        lines = fs.read_file(args["path"], 1 << 20).splitlines()[start - 1 :]
        text = content = ""
        for index, line in enumerate(lines[:count]):
            if len(text) + len(line) > 2048:
                return {"text": text, "content": content, "truncated": True}
            text += f"{start + index}: {line}\n"
            content += line + "\n"
        return {"text": text, "content": content, "truncated": len(lines) > count}
    if tool == "workspace_search":
        if len(args["query"]) > 256:
            raise ValueError("invalid_search")
        matches = []
        try:
            matches.extend(
                fs.search_text(args["query"], limit=24, budget=4 << 20, entries=512, strict=True)
            )
        except fs.SearchIncomplete:
            return {"matches": matches, "truncated": True}
        return {"matches": matches, "truncated": False}
    if tool == "workspace_create":
        if len(args["text"].encode("utf8")) > 8192:
            raise ValueError("file too large")
        fs.create_file(args["path"], args["text"])
    elif tool == "workspace_patch":
        fs.patch_file(args["path"], args["expected"], args["replacement"], limit=8192)
    else:
        raise ValueError("unknown tool")
    return {"path": args["path"]}


def load_files(pattern, inherit, headers, offset):
    import fnmatch
    import json
    import os
    from pathlib import Path

    visits = 10000
    found = set()

    def visit(directory, parts):
        nonlocal visits
        part, *rest = parts
        if part == "**" and rest:
            visit(directory, rest)
        with os.scandir(directory) as entries:
            for item in entries:
                visits -= 1
                if visits < 0:
                    raise ValueError("tree limit")
                if not fnmatch.fnmatchcase(item.name, part):
                    continue
                path = Path(item.path)
                if item.is_symlink() or (os.name == "nt" and path.is_junction()):
                    continue
                if item.is_dir(follow_symlinks=False):
                    if part == "**" or rest:
                        visit(path, parts if part == "**" else rest)
                elif not rest and item.is_file(follow_symlinks=False):
                    found.add(path.as_posix())
                    if len(found) > 64:
                        raise ValueError("file count limit")

    patterns = ["AGENTS.md", ".agents/skills/**/SKILL.md"] if inherit else [pattern]
    for glob in patterns:
        parts = glob.removeprefix("./").split("/")
        if any(p in ("", ".", "..") or "\\" in p or ":" in p for p in parts):
            raise ValueError("expected a relative pattern")
        visit(Path("."), parts)
    if not found and not inherit:
        raise ValueError("no matching files")
    # Bound the encoded page before it reaches the sandbox output pipe.
    files = {}
    size = 0
    for key in sorted(found)[offset:]:
        text = fs.read_file(key, 32768)
        if headers and key != "AGENTS.md":
            text = text.replace("\r\n", "\n")
            header, end, _ = text.partition("\n---\n")
            text = header + end
        size += len(json.dumps({key: text}, ensure_ascii=False).encode("utf-8"))
        if size > 32000:
            if not files:
                raise ValueError("file exceeds page limit")
            break
        files[key] = text
    return {"files": files, "total": len(found)}
