"""Fixed entry for independently assigned operations. Always launched with -ISB."""

from xeris import filesystem as fs


def dispatch(tool, args):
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
