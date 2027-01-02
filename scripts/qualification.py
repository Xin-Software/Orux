"""Run independent scripted suites and report every failed or blocked check."""

import argparse
import os
import platform
import subprocess
import sys
from pathlib import Path

QUICK = "brain immediate_context workflow_authoring workflow_loops"
GRAPH = "benchmarks/native_graph_smoke benchmarks/graph_isolation"
EXTENDED = """
cache_boundaries weekly brain_profiles brain_recovery delegate_workflow brain_management
publication grants documents operator_memory workflow_context context_capacity context_faults
session_contexts session_recovery workflow_outcomes workflow_templates workflow_builtins
workflow_receipts workflow_construction workflow_native_memory workflow_cancellation
workflow_operational workflow_background execution_records execution_record_notifications
qualification/ModuleAuthoring/verify registered_tools benchmarks/test_frozen benchmarks/test_navigation
"""
HOST = "benchmarks/unified_smoke execution_pressure estimation_checks"


class Checks:
    def __init__(self):
        self.results = {}

    def run(self, name, *command, needs=()):
        if name in self.results:
            raise ValueError(f"Duplicate check {name}")
        blocked = [key for key in needs if self.results[key] != "PASS"]
        if blocked:
            result = "BLOCKED by " + ", ".join(blocked)
        else:
            print(f"Running {name}", flush=True)
            try:
                code = subprocess.run(command, check=False).returncode
                result = "PASS" if code == 0 else f"FAIL ({code})"
            except OSError as error:
                print(error, file=sys.stderr)
                result = "FAIL (launch)"
        self.results[name] = result
        print(f"{result}  {name}", flush=True)

    def suites(self, names, *needs):
        for name in names.split():
            self.run(name, sys.executable, "-B", f"tests/{name}.py", needs=needs)

    def finish(self):
        failures = sum(value != "PASS" for value in self.results.values())
        total = len(self.results)
        lines = [f"### Scripted checks — {total - failures}/{total} passed", "",
                 "| Check | Result |", "|---|---|"]
        lines.extend(f"| `{name}` | {result} |" for name, result in self.results.items())
        summary = "\n".join(lines)
        print(summary)
        if path := os.getenv("GITHUB_STEP_SUMMARY"):
            with open(path, "a", encoding="utf-8") as stream:
                print(summary, file=stream)
        return int(bool(failures) or total == 0)


def frameworks(checks):
    checks.run("restore", "dotnet", "restore", "Orux.slnx")
    for config in ("Debug", "Release"):
        checks.run(config, "dotnet", "build", "Orux.slnx", "-c", config, "--no-restore",
                   needs=("restore",))
    checks.run("unit", "dotnet", "test", "tests/Orux.Tests", "-c", "Release", "--no-build",
               needs=("Release",))
    for rid in ("linux-x64", "linux-arm64"):
        for app in ("Orux.Service", "Orux.AI"):
            checks.run(f"{app}-{rid}", "dotnet", "publish", f"src/{app}", "-c", "Release",
                       "-r", rid, "--self-contained", "--no-restore", needs=("restore",))
    checks.suites("workflow_scheduling workflow_invocation", "Debug")
    checks.run("AgentFramework", "dotnet", "run", "--project", "tests/qualification/AgentFramework",
               "-c", "Release", "--no-build", needs=("Release",))


def services(checks, rid, standalone=False):
    for app in ("Orux.Service", "Orux.AI"):
        binary = f"src/{app}/bin/Release/net11.0/{rid}/publish/{app}"
        checks.run(f"smoke-{app}", sys.executable, "-B", "tests/service_smoke.py", binary,
                   needs=() if standalone else (f"{app}-{rid}",))


def main(mode):
    os.environ.pop("PYTHONOPTIMIZE", None)
    checks = Checks()
    rid = {"x86_64": "linux-x64", "aarch64": "linux-arm64"}.get(platform.machine())
    host = sys.platform == "linux" and os.geteuid() != 0
    if mode in ("services", "full") and not rid:
        raise SystemExit("Service checks require x86_64 or aarch64.")
    if mode == "services":
        services(checks, rid, standalone=True)
        return checks.finish()
    if mode == "quick":
        checks.run("Debug", "dotnet", "build", "Orux.slnx")
        checks.run("unit", "dotnet", "test", "tests/Orux.Tests", "--no-build", needs=("Debug",))
    else:
        if mode == "full":
            checks.run("lint", sys.executable, "scripts/lint.py")
        frameworks(checks)
        if mode == "frameworks":
            return checks.finish()
        services(checks, rid)

    checks.suites(QUICK, "Debug")
    if host:
        checks.suites(GRAPH, "Debug")
    elif mode == "quick":
        print("Quick checks omit graph tests without a non-root Linux account.")
    else:
        checks.results["Host checks"] = "BLOCKED — use a non-root Linux account"
    if mode == "full":
        checks.suites(EXTENDED, "Debug")
        checks.run("document recall", sys.executable, "-B", "tests/documents.py", "--recall",
                   needs=("Debug",))
        if host:
            checks.suites(HOST + " context_cost", "Debug")
            for profile in ("host", "sandbox"):
                checks.run(f"graph-{profile}", sys.executable, "-B", "tests/graph_qualification.py",
                           "--profile", profile, needs=("Debug",))
        checks.suites("openai_session_smoke", f"Orux.AI-{rid}")
        checks.suites("administration python_library", "Release")
        checks.run("orux", "./orux/check.sh")
        checks.run("environments", "bash", ".github/scripts/qualify-environments.sh", needs=("Debug",))
        checks.run("package", "./scripts/package-release.sh", needs=("restore",))
        checks.run("install", "./tests/install.sh", needs=("package",))
        checks.run("systemd", "./tests/qualification/systemd-user.sh", needs=(f"Orux.AI-{rid}",))
    return checks.finish()


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("mode", choices=("quick", "full", "frameworks", "services"))
    sys.exit(main(parser.parse_args().mode))
