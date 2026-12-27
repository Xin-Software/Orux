"""Check module direction and the actual inputs to each lint compilation."""
import json
import re
from pathlib import Path
import xml.etree.ElementTree as ET


def architecture(module, dependency):
    """Apply the layer constraints in docs/architecture.md, including transitive references."""
    name = dependency.casefold()
    reason = None
    if name.startswith(("elsa", "orux.elsa")):
        reason = "Use the Orux workflow runtime."
    elif module in {"Orux.Domain", "Orux.Contracts"} and (
        name.startswith(("orux.", "microsoft.aspnetcore", "microsoft.mxc"))
    ):
        reason = "Keep domain rules and public contracts independent."
    elif module == "Orux.Core" and name != "orux.contracts" and name.startswith(
        ("orux.", "elsa", "microsoft.aspnetcore")
    ):
        reason = "Keep Core independent of the workflow runtime, host and adapters."
    elif module == "Orux.Application" and (
        name.startswith(("microsoft.aspnetcore", "microsoft.mxc"))
        or name.startswith("orux.") and name not in {"orux.core", "orux.domain", "orux.contracts"}
    ):
        reason = "Keep application handlers independent of adapters."
    elif module == "Orux.Persistence.Sqlite" and (
        name.startswith("orux.") and name not in {
            "orux.core", "orux.domain", "orux.contracts", "orux.application"
        }
    ):
        reason = "SQLite implements application ports independently of hosting."
    elif module == "Orux.Tools" and name.startswith("orux."):
        allowed = {"orux.core", "orux.contracts"}
        if name not in allowed:
            reason = "Use Core contracts and keep workflow modules independent of other adapters."
    if module != "Orux.AI" and name.startswith(
        ("microsoft.agents.ai", "microsoft.extensions.ai", "openai", "orux.ai", "azure.ai.openai")
    ):
        reason = "Keep inference SDKs in the AI module and its executable."
    if module in {
        "Orux.Domain", "Orux.Contracts", "Orux.Core", "Orux.Application", "Orux.Tools"
    } and name.startswith(
        ("dapper", "microsoft.data.sqlite", "sqlitepclraw", "system.data.sqlite", "elsa.persistence",
         "microsoft.entityframeworkcore", "orux.persistence")
    ):
        reason = "Use Core persistence contracts. The ledger and host own database access."
    if module in {"Orux.Core", "Orux.Persistence.Sqlite"} and name.startswith("microsoft.mxc"):
        reason = "Keep process containment in the tools module."
    if reason:
        return f"{module} references {dependency}. {reason}"


def cycles(graph, locations=None):
    visited = set()
    stack = []

    def visit(node):
        if node in stack:
            chain = stack[stack.index(node):] + [node]
            path = locations[node] if locations else node
            yield f"{path}:1:1: error ARCH002: Remove dependency cycle {' -> '.join(chain)}."
            return
        if node in visited:
            return
        visited.add(node)
        stack.append(node)
        for target in graph.get(node, ()):
            yield from visit(target)
        stack.pop()

    for module in graph:
        yield from visit(module)


def project_checks(path, source):
    project = ET.fromstring(source)
    for element in project.iter():
        tag = element.tag
        name = element.get("Include", "").replace("\\", "/")
        line = next((i for i, text in enumerate(source.splitlines(), 1)
                     if f"<{tag}" in text and (not name or name in text)), 1)
        location = f"{path}:{line}:1: error"
        if path.stem in {"Orux.Domain", "Orux.Contracts"} and tag in {
            "PackageReference", "FrameworkReference", "Reference"
        }:
            yield f"{location} ARCH001: Use only the base framework in {path.stem}."
        if tag == "InternalsVisibleTo" and name != "Orux.Tests" and path.parts[0] == "src":
            yield f"{location} ARCH001: Share production contracts through public APIs."
        if tag in {"NoWarn", "WarningsNotAsErrors", "RunAnalyzers", "RunAnalyzersDuringBuild",
                   "EnableNETAnalyzers", "TreatWarningsAsErrors", "EnforceCodeStyleInBuild",
                   "GenerateDocumentationFile", "OruxLint", "CodeAnalysisRuleSet", "PackageVersion",
                   "ManagePackageVersionsCentrally", "CentralPackageTransitivePinningEnabled",
                   "CentralPackageVersionOverrideEnabled", "RestorePackagesWithLockFile",
                   "DefaultItemExcludes", "EnableDefaultCompileItems", "GeneratedCode"} or (
            tag in {"Compile", "Analyzer", "AdditionalFiles", "GlobalAnalyzerConfigFiles"}
            and any(key in element.attrib for key in ("Remove", "Exclude"))
        ):
            yield f"{location} QUALITY001: Remove the local {tag} override. Use the shared profile."
        if path.parts[0] == "src" and tag in {"ProjectReference", "PackageReference", "Reference"}:
            dependency = Path(name).stem if tag == "ProjectReference" else name
            if violation := architecture(path.stem, dependency):
                yield f"{location} ARCH001: {violation}"


def preflight(projects, configs):
    graph = {}
    for path in projects:
        source = path.read_text()
        yield from project_checks(path, source)
        graph[path.stem] = [
            Path(item.get("Include", "").replace("\\", "/")).stem
            for item in ET.fromstring(source).iter("ProjectReference")
        ]
    yield from cycles(graph, {path.stem: path for path in projects})
    for path in configs:
        if str(path) not in {".editorconfig", "lint/roslyn.globalconfig", "lint/advisory.globalconfig",
                             "Directory.Build.props", "Directory.Packages.props"}:
            yield f"{path}:1:1: error QUALITY001: Remove this override of shared build settings."


def restored_packages(project):
    path = project.parent / "obj/project.assets.json"
    assets = json.loads(path.read_text(encoding="utf-8-sig"))
    for target, libraries in assets["targets"].items():
        framework = assets["project"]["frameworks"][target.split("/")[0]]
        pins = {name.casefold(): pin for name, pin in framework.get("centralPackageVersions", {}).items()}
        direct = {name.casefold() for name in framework.get("dependencies", {})}
        for key, library in libraries.items():
            if library["type"] == "package":
                name, version = key.split("/")
                yield name, version, name.casefold() in direct, pins.get(name.casefold())


def package_checks(projects):
    """Check exact direct pins and a single resolved version for every package."""
    resolved = {}
    issues = set()
    for project in projects:
        for name, version, direct, pin in restored_packages(project):
            if (direct or pin is not None) and pin != f"[{version}]":
                issues.add(f"{project}:1:1: error QUALITY004: Pin {name} to [{version}] "
                           "in Directory.Packages.props after reviewing the dependency.")
            previous, source = resolved.setdefault(name.casefold(), (version, project))
            if version != previous:
                issues.add(f"{project}:1:1: error QUALITY004: {name} resolves to {version} "
                           f"here and {previous} in {source}. Select one shared version "
                           "in Directory.Packages.props.")
    yield from sorted(issues)


def line_width(path):
    # Python normalizes CR and CRLF. Only these other separators end a C# line.
    text = path.read_text(encoding="utf-8-sig")
    for number, line in enumerate(re.split(r"[\n\x85\u2028\u2029]", text), 1):
        if len(line.expandtabs(4)) > 100:
            yield f"{path}:{number}:1: error ORUX001: Keep lines within 100 columns."


def compilation_checks(projects, files, reports):
    missing = {path.resolve() for path in files}
    for path in files:
        if path.name.lower().endswith((".g.cs", ".g.i.cs", ".designer.cs", ".generated.cs")):
            yield f"{path}:1:1: error QUALITY003: Rename owned source to avoid generated-code handling."
    for project in projects:
        manifest = reports / (project.stem + ".txt")
        if not manifest.exists():
            yield f"{project}:1:1: error QUALITY002: Missing compilation. Check lint targets."
            continue
        inputs = set(manifest.read_text(encoding="utf-8-sig").splitlines())
        expected = {"analyzer|StyleCop.Analyzers", "analyzer|SonarAnalyzer.CSharp",
                    "config|SonarLint.xml", "config|stylecop.json",
                    "config|roslyn.globalconfig", "config|advisory.globalconfig"}
        if project.stem != "Orux.Lint":
            expected.add("analyzer|Orux.Lint")
        for item in sorted(expected - inputs):
            yield f"{project}:1:1: error QUALITY002: Restore missing {item.replace('|', ' ')}."
        for row in sorted(inputs):
            kind, value = row.split("|", 1)
            if kind == "source":
                missing.discard(Path(value).resolve())
            elif kind == "reference" and project.parts[0] == "src":
                if violation := architecture(project.stem, value):
                    yield f"{project}:1:1: error ARCH001: {violation}"
    for path in sorted(missing):
        yield f"{path}:1:1: error QUALITY002: Include this source in a linted project."
