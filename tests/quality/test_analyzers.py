"""Exercise the installed analyzers through real SDK projects outside source discovery."""
from pathlib import Path
import subprocess
import tempfile
import unittest
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[2]
# Independent expectations. Changing a limit requires a corresponding review of the tests.
LIMITS = {
    "S110": ("max", 5),
    "S1200": ("max", 30),
    "S1541": ("maximumFunctionComplexityThreshold", 15),
    "S3776": ("threshold", 15),
    "S3776Property": ("propertyThreshold", 15),
    "S1067": ("max", 3),
    "S138": ("max", 60),
    "S107": ("max", 7),
    "S134": ("maximumNestingLevel", 4),
    "S104": ("maximumFileLocThreshold", 500),
}
ADVISORY = {"S104", "S107", "S134", "S138"}


def sample(rule, n):
    if rule == "S110":
        return "class Base0 {}\n" + "".join(
            f"class Base{i+1} : Base{i} {{}}\n" for i in range(n)
        )
    if rule == "S1200":
        types = "".join(f"class T{i} {{}}\n" for i in range(n))
        props = "".join(f"public T{i}? P{i} {{ get; set; }}\n" for i in range(n))
        return types + "class Consumer {\n" + props + "}"
    if rule == "S1067":
        return "class C { bool M(bool x) => x" + " && x" * n + "; }"
    if rule == "S107":
        args = ", ".join(f"int v{i}" for i in range(n))
        return f"class C {{ void M({args}) {{}} public C({args}) {{}} }}"
    if rule == "S104":
        # Count the namespace line and both class lines in the file total.
        return "class C {\n" + "".join(f"int P{i} => 0;\n" for i in range(n - 3)) + "}"
    if rule == "S3776Property":
        return "class C { int P { get {\nint x = 0;\n" + "if (x > 0) x++;\n" * n + "return x; } } }"
    if rule == "S138":
        body = "System.Console.WriteLine();\n" * n
    elif rule == "S134":
        body = "if (x > 0) {\n" * n + "System.Console.WriteLine();\n" + "}\n" * n
    else:
        body = "if (x > 0) x++;\n" * (n - (rule == "S1541"))
    return "class C {\nvoid M(int x)\n{\n" + body + "}\n}"


def fixtures(delta=0):
    return {
        f"{rule}_{n + delta}": sample(rule, n + delta)
        for rule, (_, n) in LIMITS.items()
    }


class AnalyzerTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        (ROOT / "artifacts").mkdir(exist_ok=True)
        temp = tempfile.TemporaryDirectory(dir=ROOT / "artifacts")
        cls.addClassCleanup(temp.cleanup)
        cls.folder = Path(temp.name)
        (cls.folder / "Probe.csproj").write_text('''<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup Condition="'$(ProbeApplication)' == 'true'">
    <AssemblyName>Orux.Application</AssemblyName>
  </PropertyGroup>
  <ItemGroup Condition="'$(ProbeLimits)' == 'true'">
    <AdditionalFiles Remove="$(MSBuildThisFileDirectory)../../SonarLint.xml" />
    <AdditionalFiles Include="SonarLint.xml" />
  </ItemGroup>
  <ItemGroup Condition="'$(CheckTool)' == 'true'">
    <Compile Include="../../lint/rules/*.cs" />
    <Reference Include="Microsoft.CodeAnalysis" HintPath="$(MSBuildBinPath)/Roslyn/bincore/Microsoft.CodeAnalysis.dll" />
    <Reference Include="Microsoft.CodeAnalysis.CSharp" HintPath="$(MSBuildBinPath)/Roslyn/bincore/Microsoft.CodeAnalysis.CSharp.dll" />
  </ItemGroup>
  <Target Name="Profile" AfterTargets="CoreCompile">
    <WriteLinesToFile File="profile.txt" Overwrite="true"
      Lines="@(Analyzer->'%(Filename)');@(AdditionalFiles->'%(Filename)%(Extension)');@(GlobalAnalyzerConfigFiles->'%(Filename)%(Extension)')" />
  </Target>
</Project>''')
        subprocess.run(["dotnet", "restore", "-v:q"], cwd=cls.folder, check=True)

    def build(self, files, *, lint=True, modified=False, success=True, tool=False, contracts="", application=False):
        for path in self.folder.glob("*.cs"):
            path.unlink()
        if contracts:
            (self.folder / "Contracts.cs").write_text(contracts)
        for name, code in files.items():
            (self.folder / f"{name}.cs").write_text(f"namespace N{name};\n" + code)
        command = ["dotnet", "build", "--no-restore", "--tl:off", "-v:q", "--no-dependencies",
                   f"-p:OruxLint={str(lint).lower()}", f"-p:ProbeLimits={str(modified).lower()}",
                   f"-p:CheckTool={str(tool).lower()}"]
        if application:
            command.append("-p:ProbeApplication=true")
        result = subprocess.run(command, cwd=self.folder, text=True,
                                stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
        log = "\n".join(dict.fromkeys(result.stdout.splitlines()))
        self.assertEqual(result.returncode == 0, success, log)
        return log

    def test_lint_tool_with_its_own_analyzers(self):
        # The bootstrap build cannot load its own analyzer assembly.
        self.build({}, tool=True)

    def test_thresholds(self):
        log = self.build({**fixtures(), **fixtures(1)}, success=False)
        for rule, (_, n) in LIMITS.items():
            code = rule.removesuffix("Property")
            severity = "warning" if code in ADVISORY else "error"
            with self.subTest(rule=rule):
                self.assertNotRegex(log, rf"{rule}_{n}\.cs.*: (?:error|warning) {code}:")
                self.assertRegex(log, rf"{rule}_{n+1}\.cs.*: {severity} {code}:")

    def test_parameters_are_consumed(self):
        # Defaults can mask a misspelled key. Shift every limit below its boundary.
        config = ET.parse(ROOT / "SonarLint.xml")
        for rule, (key, n) in LIMITS.items():
            code = rule.removesuffix("Property")
            value = config.find(f"./Rules/Rule[Key='{code}']/Parameters/Parameter[Key='{key}']/Value")
            self.assertIsNotNone(value, f"Missing {code}.{key}")
            self.assertEqual(value.text, str(n))
            value.text = str(n - 1)
        config.write(self.folder / "SonarLint.xml")
        log = self.build(fixtures(), modified=True, success=False)
        self.assertIn("accessor to reduce its Cognitive Complexity from 15 to the 14 allowed", log)
        for rule, (_, n) in LIMITS.items():
            code = rule.removesuffix("Property")
            with self.subTest(rule=rule):
                self.assertRegex(log, rf"{rule}_{n}\.cs.*: (?:error|warning) {code}:")

    def test_advisories_and_ordinary_build(self):
        profile = self.folder / "profile.txt"
        lint_inputs = {"SonarAnalyzer.CSharp", "Orux.Lint", "SonarLint.xml",
                       "advisory.globalconfig", "roslyn.globalconfig"}
        files = {rule: sample(rule, LIMITS[rule][1]+1) for rule in ADVISORY}
        log = self.build(files)
        self.assertTrue(lint_inputs.union({"StyleCop.Analyzers", "stylecop.json"})
                        <= set(profile.read_text().splitlines()))
        for rule in ADVISORY:
            self.assertIn(f"warning {rule}:", log)
        self.assertIn("Constructor has 8 parameters", log)
        regular = self.build({**fixtures(1), "Undocumented": "public class Exposed {}"}, lint=False)
        self.assertNotRegex(regular, r"(warning|error) (S\d+|CS1591):")
        self.assertTrue(lint_inputs.isdisjoint(profile.read_text().splitlines()))

    def test_shared_policy(self):
        props = ET.parse(ROOT / "Directory.Build.props")
        self.assertEqual(props.findtext(".//TreatWarningsAsErrors"), "true")
        self.assertEqual(set(props.findtext(".//WarningsNotAsErrors").split(";")), ADVISORY)
        self.assertIsNone(props.find(".//NoWarn"))
        editor = (ROOT / ".editorconfig").read_text()
        sections = [line.strip() for line in editor.splitlines() if line.lstrip().startswith("[")]
        self.assertEqual(sections, ["[*.cs]"], "Keep one shared C# profile")
        self.assertNotIn("generated_code", editor.lower())

    def test_incomplete_switches(self):
        log = self.build({
            "Statement": "enum E { A, B } class C { void M(E e) { switch(e) { case E.A: break; } } }",
            "Expression": "class C { int M(int n) => n switch { 1 => 1 }; }",
            "Unnamed": "enum E { A } class C { int M(E e) => e switch { E.A => 1 }; }",
        }, success=False)
        for rule in ("IDE0010", "CS8509", "CS8524"):
            self.assertIn(f"error {rule}:", log)

    def test_transitive_dispatch(self):
        contracts = """
            namespace Xin.Libs.Framework {
                interface ICommandBus { void SendAsync(); }
                interface ICommandHandler { void Handle(); }
            }
        """
        code = """
            using Xin.Libs.Framework;
            class Coordinator(ICommandBus bus) {
                public void Dispatch() => bus.SendAsync();
                public void Read() { }
            }
            class Handler(Coordinator service) : ICommandHandler {
                public void Handle() => service.Dispatch();
            }
        """
        log = self.build({"Nested": code}, contracts=contracts, success=False,
                         application=True)
        self.assertIn("error ORUX008:", log)
        self.build({"Read": code.replace("service.Dispatch()", "service.Read()")},
                   contracts=contracts, application=True)

    def test_execution_boundaries(self):
        cases = {
            "Agent": "using P = System.Diagnostics.Process; class Tool { void M() => P.Start(\"bash\"); }",
            "Activity": "class A { bool M(System.Diagnostics.Process p) => p.Start(); }",
            "Delegate": "class A { Func<bool> M(System.Diagnostics.Process p) => p.Start; }",
            "Sdk": "class Tool { void M() => Microsoft.Mxc.Sdk.V1.MxcContainer.Spawn(); }",
            "Ungoverned": "class Tool { void M(Orux.Tools.MxcProvider p) => p.Dispatch(); }",
            "Bypass": "class Tool { void M(Orux.Tools.MxcProvider p) => p.Execute(); }",
            "Admission": "class A { object M() => new Orux.Application.Runs.Commands.AdmitRun(); }",
            "Settlement": (
                "class Tool { void M(Orux.Application.ToolExecution.ToolOperations t)"
                " => t.SettleProcess(); }"
            ),
            "Elsa": "class Tool { void M(Elsa.Workflows.IWorkflowClient c) => c.RunInstanceAsync(); }",
        }
        log = self.build(cases, contracts="""
                namespace Microsoft.Mxc.Sdk.V1 { static class MxcContainer { public static void Spawn() {} } }
                namespace Orux.Tools { class MxcProvider { public void Execute() {} public void Dispatch() {} } }
                namespace Orux.Application.Runs.Commands { class AdmitRun {} }
                namespace Orux.Application.ToolExecution {
                    class ToolOperations { public void SettleProcess() {} }
                }
                namespace Elsa.Workflows { interface IWorkflowClient { void RunInstanceAsync(); } }
            """, success=False)
        for name in cases:
            self.assertRegex(log, rf"{name}\.cs.*: error ORUX007:")
        self.build({"Native": "class Process { public void Start() {} void M() => Start(); }"})

    def test_local_overrides(self):
        cases = {
            "Pragma": "\n#pragma warning disable CS1591\nclass C {}",
            "All": "\n#pragma warning disable\nclass C {}",
            "Conditional": "\n#if NET11_0\n#pragma warning disable\n#endif\nclass C {}",
            "Debug": "\n#if DEBUG\n#pragma warning disable\n#endif\nclass C {}",
            "Release": '#if !DEBUG\n[System.CodeDom.Compiler.GeneratedCode("tool", "1")]\n#endif\nclass C {}',
            "Experimental": "#pragma warning disable MAAI001\nclass C {}",
            "Generated": '[System.CodeDom.Compiler.GeneratedCode("tool", "1")] class C {}',
            "Marker": "\n// <auto-generated/>\nclass C {}",
            "OtherMarker": "\n// <autogenerated/>\nclass C {}",
            "Alias": 'using Hide = System.Diagnostics.CodeAnalysis.SuppressMessageAttribute; '
                     '[Hide("Cat", "S110")] class C {}',
            "Trim": '[System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessage("Cat", "S110")] class C {}',
        }
        log = self.build(cases, success=False)
        for name in cases:
            self.assertRegex(log, rf"{name}\.cs.*: error QUALITY003:")
        self.build({"Literal": 'class C { string P => "#pragma warning disable"; }'})

    def test_sdk_statement_layout(self):
        path = self.folder / "Branches.cs"
        path.write_text("""class Branches
{
    void Run(bool ok)
    {
        if (ok) return;
        else Run(true);
    }
}
""")
        subprocess.run(["dotnet", "format", "whitespace", "Probe.csproj", "--no-restore",
                        "--include", path.name], cwd=self.folder, check=True)
        self.assertIn("if (ok)\n            return;\n        else\n            Run(true);",
                      path.read_text())

    def test_wrapped_lists(self):
        self.build({"Valid": """class C
        {
            [System.Obsolete(
                "reason",
                false)]
            void F(
                int a,
                int b)
            {
                F(
                    a,
                    b);
            }
        }"""})

    def test_selected_rules(self):
        cases = {
            "ORUX002": "class C { dynamic[] M(List<dynamic> arg) => arg.ToArray(); }",
            "IDE0005": "using System.Net; class C {}",
            "IDE0008": "class C { void M() { var n = F(); } int F() => 2; }",
            "IDE0010": "enum E { A, B } class C { void F(E e) { switch(e) { case E.A: break; default: break; } } }",
            "IDE0072": "enum E { A, B } class C { int F(E e) => e switch { E.A => 0, _ => 1 }; }",
            "CS1591": "public class Exposed {}",
            "SA1107": "class C { void F() { F(); return; } }",
            "SA1111": "class C { void F(\nint a,\nint b\n) {} }",
            "SA1116": "class C { void F(int a,\nint b) {} }",
            "SA1117": "class C { void F(\nint a, int b,\nint c) {} }",
            "SA1501": "class C { void F(bool ok) { if (ok) { F(false); } } }",
            "SA1604": "\n/// <remarks>Text.</remarks>\npublic class C {}",
            "S3358": "class C { int F(bool a, bool b) => a ? b ? 1 : 2 : 3; }",
            "S1125": "class C { bool F(bool x) => x == true; }",
            "S1854": "class C { int F(int x) { int y = x + 1; y = x; return y; } }",
        }
        log = self.build(cases, success=False)
        for rule in cases:
            with self.subTest(rule=rule):
                self.assertRegex(log, rf"{rule}\.cs.*: error {rule}:")

    def test_valid_switches_and_visibility(self):
        self.build({"Allowed": """
            enum E { A, B }
            class C {
                int dynamic = 1;
                int Read(int dynamic) => this.dynamic + dynamic;
                public void M(E e, int x) {
                    if (x < 0) return;
                    switch (x) { case 1: break; }
                    switch (e) { case E.A: break; case E.B: break; }
                }
            }"""})
