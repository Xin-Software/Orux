#!/usr/bin/env python3
"""Enforce C# style on lines added or edited since a Git revision."""

import argparse
import json
import os
from pathlib import Path
import re
import subprocess
import tempfile
import xml.etree.ElementTree as ET


ROOT = Path(__file__).resolve().parents[1]
HUNK = re.compile(r"^@@ .* \+(\d+)(?:,(\d+))? @@", re.MULTILINE)
DOCUMENTATION_RULES = {"CS1591", "SA1604"}
DIAGNOSTIC = re.compile(r"^(.+?)\((\d+),\d+\): warning ((?:IDE|SA|CS)\d+): (.+)")
AST_GREP = ("npx", "--yes", "--package=@ast-grep/cli@0.51.4", "--", "ast-grep")


def git(*args):
    return subprocess.check_output(["git", *args], text=True)


def changed_lines(path, base, untracked):
    if untracked:
        return set(range(1, len(path.read_text(encoding="utf-8-sig").splitlines()) + 1))
    patch = git("diff", "--no-ext-diff", "--no-textconv", "--no-renames", "-U0", base, "--", str(path))
    return {
        line
        for start, count in HUNK.findall(patch)
        for line in range(int(start), int(start) + int(count or "1"))
    }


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
        # ast-grep reports UTF-8 byte columns.
        before = lines[first].encode()[:start["column"]].decode().strip()
        after = lines[last].encode()[end["column"]:].decode().strip()
        comment_or_empty = not after or after.startswith(("//", "/*"))
        if rule == "ORUX004":
            if match["text"].startswith("if"):
                if before in ("", "else") and first != last:
                    continue
                last = first
            elif not before and comment_or_empty:
                continue
        if rule == "ORUX005" and not before and re.fullmatch(r",?\s*(?://.*|/\*.*\*/)?", after):
            continue
        yield path, first + 1, last + 1, rule, match["message"]


def build_issues(target):
    subprocess.run(["dotnet", "restore", str(target), "--locked-mode"], check=True)
    with tempfile.TemporaryFile(mode="w+", encoding="utf-8") as log:
        build = subprocess.run(
            ["dotnet", "build", str(target), "--no-restore", "-t:Rebuild",
             "-p:OruxLint=true", "-v:q", "--tl:off"],
            stdout=log, stderr=subprocess.STDOUT,
        )
        log.seek(0)
        if build.returncode:
            print(log.read(), end="")
            raise SystemExit(build.returncode)
        for line in log:
            if match := DIAGNOSTIC.match(line):
                path, number, rule, message = match.groups()
                yield Path(path).resolve(), int(number), rule, message.partition(" [")[0]


def compiler_issues(changed_paths):
    solution = Path("Orux.slnx")
    yield from build_issues(solution)
    files = [path.relative_to(ROOT) for path in changed_paths]
    solution_projects = {Path(project.attrib["Path"]) for project in ET.parse(solution).iter("Project")}
    projects = git("ls-files", "-z", "--cached", "--others", "--exclude-standard", "--", "*.csproj")
    for project in sorted({Path(name) for name in projects.split("\0") if name} - solution_projects):
        if project.is_file() and any(project.parent in path.parents for path in files):
            yield from build_issues(project)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--base", default="HEAD", help="Git revision to compare with the worktree")
    args = parser.parse_args()
    os.chdir(ROOT)
    base = git("rev-parse", "--verify", f"{args.base}^{{commit}}").strip()
    untracked = set(git("ls-files", "-z", "--others", "--exclude-standard", "--", "*.cs").split("\0"))
    tracked = set(git("diff", "--name-only", "--no-renames", "-z", base, "--", "*.cs").split("\0"))
    files = {}
    changes = {}
    issues = set()
    for name in sorted((tracked | untracked) - {""}):
        path = Path(name)
        if not path.is_file():
            continue
        edited = changed_lines(path, base, name in untracked)
        if not edited:
            continue
        changes[path.resolve()] = edited
        lines = path.read_text(encoding="utf-8-sig").splitlines()
        files[path] = lines
        for number in edited:
            if len(lines[number - 1].expandtabs(4)) > 100:
                issues.add((path, number, "ORUX001", "Keep lines at or below 100 columns."))
    tracked_sources = git("ls-files", "-z", "--", "*.cs").split("\0")
    for name in filter(None, tracked_sources):
        path = Path(name)
        if path not in files and path.is_file():
            files[path] = path.read_text(encoding="utf-8-sig").splitlines()
    for path, first, last, rule, message in syntax_issues(files):
        edited = changes.get(path.resolve(), set())
        if rule == "ORUX002" or edited.intersection(range(first, last + 1)):
            issues.add((path, first, rule, message))

    documentation_warnings = set()
    for path, line, rule, message in compiler_issues(changes):
        if not path.is_relative_to(ROOT):
            continue
        finding = (path.relative_to(ROOT), line, rule, message)
        if line in changes.get(path, ()):
            issues.add(finding)
        elif rule in DOCUMENTATION_RULES:
            documentation_warnings.add(finding)

    for path, line, rule, message in sorted(documentation_warnings):
        print(f"{path}:{line}: warning {rule}: {message}")
    for path, line, rule, message in sorted(issues):
        print(f"{path}:{line}: error {rule}: {message}")
    return bool(issues)


if __name__ == "__main__":
    raise SystemExit(main())
