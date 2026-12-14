from pathlib import Path
import unittest
import tempfile

from scripts.quality import architecture, compilation_checks, cycles, project_checks


class ArchitectureTests(unittest.TestCase):
    def test_supported_edges(self):
        for module, dependency in [
            ("Orux.Core", "System.Text.Json"),
            ("Orux.Tools", "Orux.Elsa"),
            ("Orux.Elsa", "Orux.Core"),
            ("Orux.AI.Module", "Microsoft.Extensions.AI"),
            ("Orux.Hosting", "Microsoft.Data.Sqlite"),
            ("Orux.Persistence.Sqlite", "Microsoft.Data.Sqlite"),
        ]:
            self.assertIsNone(architecture(module, dependency))

    def test_forbidden_edges(self):
        for module, dependency in [
            ("Orux.Core", "Orux.Hosting"),
            ("Orux.Core", "Elsa.Workflows.Core"),
            ("Orux.Core", "Microsoft.AspNetCore.Http"),
            ("Orux.Elsa", "Orux.Persistence.Sqlite"),
            ("Orux.Tools", "Microsoft.Data.Sqlite.Core"),
            ("Orux.AI.Module", "Orux.Tools"),
            ("Orux.Hosting", "Microsoft.Agents.AI"),
            ("Orux.Service", "OpenAI"),
            ("Orux.Service", "Orux.AI.Module"),
        ]:
            with self.subTest(module=module, dependency=dependency):
                message = architecture(module, dependency)
                self.assertIn(module, message)
                self.assertIn(dependency, message)

    def test_cycle(self):
        self.assertFalse(list(cycles({"A": ["B"], "B": []})))
        error, = cycles({"A": ["B"], "B": ["C"], "C": ["A"]})
        self.assertIn("A -> B -> C -> A", error)

    def test_project_bypasses(self):
        for tag in [
            "<NoWarn>S110</NoWarn>", '<Compile Remove="Ignore.cs"/>',
            "<RunAnalyzers>false</RunAnalyzers>", "<TreatWarningsAsErrors>false</TreatWarningsAsErrors>",
            '<PackageReference Include="Microsoft.Data.Sqlite"/>',
            '<ProjectReference Include="../Orux.Hosting/Orux.Hosting.csproj"/>',
        ]:
            with self.subTest(tag=tag):
                self.assertTrue(list(project_checks(
                    Path("src/Orux.Core/Orux.Core.csproj"), f"<Project>{tag}</Project>"
                )))

    def test_evaluated_inputs(self):
        with tempfile.TemporaryDirectory() as directory:
            folder = Path(directory)
            project = Path("src/Orux.Core/Orux.Core.csproj")
            (folder / "Orux.Core.txt").write_text("reference|Microsoft.Data.Sqlite\n")
            errors = list(compilation_checks([project], [Path("Hidden.g.cs")], folder))
            for expected in ("Microsoft.Data.Sqlite", "SonarAnalyzer.CSharp", "Orux.Lint",
                             "SonarLint.xml", "Include this source", "Rename owned source"):
                self.assertTrue(any(expected in message for message in errors), expected)
