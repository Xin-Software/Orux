import json
from pathlib import Path
import unittest
import tempfile

from scripts.lint import quality


class ArchitectureTests(unittest.TestCase):
    def test_supported_edges(self):
        for module, dependency in [
            ("Orux.Application", "System.Text.Json"),
            ("Orux.Application", "Orux.Domain"),
            ("Orux.Application", "Orux.Contracts"),
            ("Orux.Persistence.Sqlite", "Orux.Application"),
            ("Orux.Tools", "Orux.Application"),
            ("Orux.Tools", "Orux.Contracts"),
            ("Orux.AI", "Orux.Hosting"),
            ("Orux.AI", "Microsoft.Extensions.AI"),
            ("Orux.Hosting", "Microsoft.Data.Sqlite"),
            ("Orux.Persistence.Sqlite", "Microsoft.Data.Sqlite"),
        ]:
            self.assertIsNone(quality.architecture(module, dependency))

    def test_domain_and_contracts_use_only_the_base_framework(self):
        for module in ("Orux.Domain", "Orux.Contracts"):
            path = Path(f"src/{module}/{module}.csproj")
            for tag in ("FrameworkReference", "PackageReference", "Reference"):
                source = f'<Project><{tag} Include="Microsoft.Extensions.DependencyInjection"/></Project>'
                with self.subTest(module=module, tag=tag):
                    self.assertTrue(any(quality.project_checks(path, source)))

    def test_forbidden_edges(self):
        for module, dependency in [
            ("Orux.Domain", "Orux.Application"),
            ("Orux.Domain", "Orux.Contracts"),
            ("Orux.Contracts", "Orux.Domain"),
            ("Orux.Contracts", "Dapper"),
            ("Orux.Persistence.Sqlite", "Orux.Hosting"),
            ("Orux.Application", "Orux.Hosting"),
            ("Orux.Application", "Orux.Tools"),
            ("Orux.Application", "Orux.Persistence.Sqlite"),
            ("Orux.Application", "Microsoft.Data.Sqlite"),
            ("Orux.Application", "Microsoft.Mxc.Sdk"),
            ("Orux.AI", "Elsa.Workflows"),
            ("Orux.Tools", "Orux.Elsa"),
            ("Orux.Tools", "Dapper"),
            ("Orux.Application", "Elsa.Workflows.Core"),
            ("Orux.Application", "Microsoft.AspNetCore.Http"),
            ("Orux.Tools", "Orux.Persistence.Sqlite"),
            ("Orux.Tools", "Microsoft.Data.Sqlite.Core"),
            ("Orux.Hosting", "Elsa.Persistence.Dapper"),
            ("Orux.Hosting", "Microsoft.Agents.AI"),
            ("Orux.Service", "OpenAI"),
            ("Orux.Service", "Orux.AI"),
        ]:
            with self.subTest(module=module, dependency=dependency):
                message = quality.architecture(module, dependency)
                self.assertIn(module, message)
                self.assertIn(dependency, message)

    def test_assembly_friendship(self):
        path = Path("src/Orux.Application/Orux.Application.csproj")
        def errors(friend):
            source = f'<Project><InternalsVisibleTo Include="{friend}" /></Project>'
            return list(quality.project_checks(path, source))
        self.assertFalse(errors("Orux.Tests"))
        self.assertIn("ARCH001", errors("Orux.Hosting")[0])

    def test_cycle(self):
        self.assertFalse(list(quality.cycles({"A": ["B"], "B": []})))
        error, = quality.cycles({"A": ["B"], "B": ["C"], "C": ["A"]})
        self.assertIn("A -> B -> C -> A", error)

    def test_project_bypasses(self):
        for tag in [
            "<NoWarn>S110</NoWarn>", '<Compile Remove="Ignore.cs"/>',
            '<PackageVersion Include="Example" Version="[1.0.0]"/>',
            "<RunAnalyzers>false</RunAnalyzers>", "<TreatWarningsAsErrors>false</TreatWarningsAsErrors>",
            '<PackageReference Include="Microsoft.Data.Sqlite"/>',
            '<ProjectReference Include="../Orux.Hosting/Orux.Hosting.csproj"/>',
        ]:
            with self.subTest(tag=tag):
                self.assertTrue(list(quality.project_checks(
                    Path("src/Orux.Application/Orux.Application.csproj"), f"<Project>{tag}</Project>"
                )))

    @staticmethod
    def write_packages(directory, name, pins, child="2.0.0"):
        project = Path(directory) / name / f"{name}.csproj"
        assets = project.parent / "obj/project.assets.json"
        assets.parent.mkdir(parents=True, exist_ok=True)
        libraries = {"Direct/1.0.0": {"type": "package"}, f"Child/{child}": {"type": "package"},
                     "Local/1.0.0": {"type": "project"}}
        framework = {"centralPackageVersions": pins, "dependencies": {"Direct": {}}}
        data = {"project": {"frameworks": {"net11.0": framework}},
                "targets": {"net11.0": libraries, "net11.0/linux-x64": libraries}}
        assets.write_text(json.dumps(data))
        return project

    def test_exact_direct_pins_and_optional_transitive_pins(self):
        with tempfile.TemporaryDirectory() as directory:
            for pins in ({}, {"Direct": "1.0.0"}, {"Direct": "[2.0.0]"},
                         {"Direct": "[1.0.0]", "Child": "[1.0.0]"}):
                with self.subTest(pins=pins):
                    project = self.write_packages(directory, "Example", pins)
                    error, = quality.package_checks([project])
                    self.assertIn("QUALITY004: Pin", error)

    def test_versions_must_agree_across_projects(self):
        with tempfile.TemporaryDirectory() as directory:
            pins = {"Direct": "[1.0.0]"}
            first = self.write_packages(directory, "First", pins)
            second = self.write_packages(directory, "Second", pins)
            self.assertEqual(list(quality.package_checks([first, second])), [])
            self.write_packages(directory, "Second", pins, child="3.0.0")
            error, = quality.package_checks([first, second])
            for expected in ("First.csproj", "Second.csproj", "Child", "2.0.0", "3.0.0"):
                self.assertIn(expected, error)

    def test_evaluated_inputs(self):
        with tempfile.TemporaryDirectory() as directory:
            folder = Path(directory)
            project = Path("src/Orux.Application/Orux.Application.csproj")
            (folder / "Orux.Application.txt").write_text("reference|Microsoft.Data.Sqlite\n")
            errors = list(quality.compilation_checks([project], [Path("Hidden.g.cs")], folder))
            for expected in ("Microsoft.Data.Sqlite", "SonarAnalyzer.CSharp", "Orux.Lint",
                             "SonarLint.xml", "Include this source", "Rename owned source"):
                self.assertTrue(any(expected in message for message in errors), expected)
