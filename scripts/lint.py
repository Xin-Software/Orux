#!/usr/bin/env python3
"""Enforce C# style across the repository."""

import json
import os
from pathlib import Path
import re
import subprocess
import xml.etree.ElementTree as ET


ROOT = Path(__file__).resolve().parents[1]
AST_GREP = ("npx", "--yes", "--package=@ast-grep/cli@0.51.4", "--", "ast-grep")


def git(*args):
    return subprocess.check_output(["git", *args], text=True)


def syntax_issues(files):
    if not files:
        return
    result = subprocess.run(
        [*AST_GREP, "scan", "--json=compact", "--", *map(str, files)],
        text=True, stdout=subprocess.PIPE, check=True,
    )
    for match in json.loads(result.stdout or "[]"):
        path = Path(match["file"])
        lines = files[path]
        rule = match["ruleId"]
        start = match["range"]["start"]
        end = match["range"]["end"]
        first = start["line"]
        last = end["line"]
        before = lines[first][:start["column"]].strip()
        after = lines[last][end["column"]:].strip()
        comment_or_empty = not after or after.startswith(("//", "/*"))
        if rule == "ORUX004":
            if match["text"].startswith("if"):
                if before in ("", "else") and first != last:
                    continue
            elif not before and comment_or_empty:
                continue
        if rule == "ORUX005" and not before and re.fullmatch(r",?\s*(?://.*|/\*.*\*/)?", after):
            continue
        yield path, first + 1, rule, match["message"]


def build(target):
    subprocess.run(["dotnet", "restore", str(target), "--locked-mode"], check=True)
    subprocess.run(
        ["dotnet", "format", "whitespace", str(target), "--no-restore", "--verify-no-changes"],
        check=True,
    )
    subprocess.run(
        ["dotnet", "build", str(target), "--no-restore", "-t:Rebuild", "-p:OruxLint=true"],
        check=True,
    )


def build_projects():
    solution = Path("Orux.slnx")
    build(solution)
    members = {Path(project.attrib["Path"]) for project in ET.parse(solution).iter("Project")}
    projects = git("ls-files", "-z", "--cached", "--others", "--exclude-standard", "--", "*.csproj")
    for project in sorted({Path(name) for name in projects.split("\0") if name} - members):
        if project.is_file():
            build(project)


def main():
    os.chdir(ROOT)
    sources = git("ls-files", "-z", "--cached", "--others", "--exclude-standard", "--", "*.cs")
    files = {}
    issues = set()
    for name in sorted(filter(None, sources.split("\0"))):
        path = Path(name)
        if not path.is_file():
            continue
        lines = path.read_text(encoding="utf-8-sig").splitlines()
        files[path] = lines
        for number, line in enumerate(lines, 1):
            if len(line.expandtabs(4)) > 100:
                issues.add((path, number, "ORUX001", "Keep lines at or below 100 columns."))
    issues.update(syntax_issues(files))
    for path, line, rule, message in sorted(issues):
        print(f"{path}:{line}: error {rule}: {message}")
    try:
        build_projects()
    except subprocess.CalledProcessError as error:
        return error.returncode
    return bool(issues)


if __name__ == "__main__":
    raise SystemExit(main())
