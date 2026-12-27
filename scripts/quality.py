"""Check module direction and the actual inputs to each lint compilation."""
import json
from pathlib import Path
import xml.etree.ElementTree as ET


if __package__:
    from .lint_policy import PRODUCT, architecture, reference_issue
    from .width import line_width as check_width
else:
    from lint_policy import PRODUCT, architecture, reference_issue
    from width import line_width as check_width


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
        include = element.get("Include", "")
        line = next((i for i, text in enumerate(source.splitlines(), 1)
                     if f"<{tag}" in text and (not include or include in text)), 1)
        location = f"{path}:{line}:1: error"
        name = include.replace("\\", "/")
        if issue := reference_issue(path, tag, name):
            yield f"{location} ARCH001: {issue}"
            continue
        if tag in {"NoWarn", "WarningsNotAsErrors", "RunAnalyzers", "RunAnalyzersDuringBuild",
                   "EnableNETAnalyzers", "TreatWarningsAsErrors", "EnforceCodeStyleInBuild",
                   "GenerateDocumentationFile", f"{PRODUCT}Lint", "CodeAnalysisRuleSet", "PackageVersion",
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
    return check_width(path, PRODUCT)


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
        if project.stem != f"{PRODUCT}.Lint":
            expected.add(f"analyzer|{PRODUCT}.Lint")
        for item in sorted(expected - inputs):
            yield f"{project}:1:1: error QUALITY002: Restore missing {item.replace('|', ' ')}."
        for row in sorted(inputs):
            kind, separator, value = row.partition("|")
            if not kind or not separator or not value:
                yield f"{project}:1:1: error QUALITY002: Invalid compilation input. Check lint targets."
                continue
            if kind == "source":
                missing.discard(Path(value).resolve())
            elif kind == "reference" and project.parts[0] == "src":
                if violation := architecture(project.stem, value):
                    yield f"{project}:1:1: error ARCH001: {violation}"
    for path in sorted(missing):
        yield f"{path}:1:1: error QUALITY002: Include this source in a linted project."
