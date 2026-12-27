#!/usr/bin/env python3
"""Enforce the repository's C# profile, including standalone projects."""

import os
from pathlib import Path
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ET

from lint_policy import PRODUCT
from quality import compilation_checks, line_width, package_checks, preflight


ROOT = Path(__file__).resolve().parents[1]


def tracked(*patterns):
    names = subprocess.check_output(
        ["git", "ls-files", "-z", "--cached", "--others", "--exclude-standard", "--", *patterns],
        text=True,
    )
    return sorted({Path(name) for name in names.split("\0") if name and Path(name).is_file()})


def build(projects, reports):
    # One graph prevents rebuilding common dependencies for each standalone probe.
    solution = reports / "All.slnx"
    root = ET.Element("Solution")
    for project in projects:
        ET.SubElement(root, "Project", Path=os.path.relpath(project, reports))
    ET.ElementTree(root).write(solution)
    subprocess.run(
        ["dotnet", "restore", solution, f"-p:{PRODUCT}Lint=true"], check=True
    )
    subprocess.run(
        ["dotnet", "format", "whitespace", solution, "--no-restore", "--verify-no-changes"],
        check=True,
    )
    # Recompile once so analyzer configuration changes and advisories are always visible.
    subprocess.run(
        ["dotnet", "msbuild", solution, "-t:Rebuild", "-m", "-v:minimal", "-tl:off",
         "-clp:NoSummary", f"-p:{PRODUCT}Lint=true", f"-p:{PRODUCT}LintReports={reports}"],
        check=True,
    )


def report(issues):
    failed = False
    for message in issues:
        print(message, file=sys.stderr)
        failed = True
    return failed


def main():
    os.chdir(ROOT)
    projects = tracked("*.csproj")
    configs = tracked(".editorconfig", "*/.editorconfig", "*.globalconfig",
                      "Directory.Build.props", "*/Directory.Build.props",
                      "Directory.Packages.props", "*/Directory.Packages.props",
                      "Directory.Build.targets", "*/Directory.Build.targets")
    if report(preflight(projects, configs)):
        return 1

    sources = tracked("*.cs")
    if report(issue for path in sources for issue in line_width(path)):
        return 1
    Path("artifacts").mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory(dir=ROOT / "artifacts") as directory:
        reports = Path(directory)
        build(projects, reports)
        failed = report(compilation_checks(projects, sources, reports))
        failed |= report(package_checks(projects))
    subprocess.run([sys.executable, "-m", "unittest", "discover", "-s", "tests/quality"], check=True)
    subprocess.run(
        ["dotnet", "test", f"{PRODUCT}.slnx", "--no-build", f"-p:{PRODUCT}Lint=true",
         "--", "RunConfiguration.TreatNoTestsAsError=true"],
        check=True,
    )
    return int(failed)


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except subprocess.CalledProcessError as error:
        raise SystemExit(error.returncode) from None
