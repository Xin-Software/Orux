using System.Text.Json;
using Orux.Core;
using Orux.Persistence.Sqlite;
using Orux.Tools;
using Xunit;

namespace Orux.Tests;

/// <summary>Exercises a fixed executable with a real tool grant and durable dispatch.</summary>
public sealed class ExecutableToolTests
{
    /// <summary>Reject unsafe definitions before dispatch, even without a live backend.</summary>
    [Theory]
    [InlineData("/usr/bin/printf", """[{"option":{"type":"string"}}]""")]
    [InlineData("/usr/bin/printf", """["--",{"text":{"type":"object"}}]""")]
    [InlineData("/usr/bin/printf", """["--",{"a":{"type":"string"}},{"a":{"type":"integer"}}]""")]
    [InlineData("/usr/bin/orux-missing-executable", "[]")]
    [InlineData("printf", "[]")]
    [InlineData("/usr/bin/../bin/printf", "[]")]
    [InlineData("/dev/null", "[]")]
    public void RejectInvalidDefinition(string path, string arguments)
    {
        if (!OperatingSystem.IsLinux())
            return;
        var definition = new ExecutableDefinition(
            "literal",
            "Print an argument.",
            path,
            JsonSerializer.Deserialize<JsonElement[]>(arguments)!
        );
        Assert.Throws<InvalidDataException>(() => Register(definition));
    }

    /// <summary>Only explicit option values are valid. Changes invalidate old pins.</summary>
    [Fact]
    public void ClosedOptionsAndRevision()
    {
        if (!OperatingSystem.IsLinux())
            return;
        var definition = new ExecutableDefinition(
            "count",
            "Count bytes.",
            "/usr/bin/wc",
            JsonSerializer.Deserialize<JsonElement[]>(
                """[{"mode":{"type":"string","enum":["-c","-l"]}},"--","file"]"""
            )!
        );
        IRegisteredTool tool = Register(definition);
        tool.ValidateInput(JsonSerializer.SerializeToElement(new { mode = "-c" }));
        Assert.Throws<InvalidDataException>(
            () => tool.ValidateInput(JsonSerializer.SerializeToElement(new { mode = "--help" }))
        );
        string revision = tool.Resource.Revision;
        Assert.Equal(revision, Register(definition).Resource.Revision);
        Assert.NotEqual(revision, Register(definition with { Approval = true }).Resource.Revision);
        Assert.NotEqual(
            revision,
            Register(definition with { Executable = "/usr/bin/printf" }).Resource.Revision
        );
        Assert.NotEqual(
            revision,
            Register(definition with { Arguments = [] }).Resource.Revision
        );
    }

    /// <summary>Pin the output contract and the target of an executable link.</summary>
    [Fact]
    public void InstalledProgramRevision()
    {
        if (!OperatingSystem.IsLinux())
            return;
        DirectoryInfo root = Directory.CreateTempSubdirectory();
        try
        {
            string path = Path.Combine(root.FullName, "print");
            File.CreateSymbolicLink(path, "/usr/bin/printf");
            var definition = new ExecutableDefinition("print", "Print.", path, []);
            JsonElement schema = JsonSerializer.SerializeToElement(new { type = "integer" });
            ExecutableTool tool = Register(definition with { Output = schema });
            Assert.True(JsonElement.DeepEquals(schema, tool.Descriptor.OutputSchema));
            Assert.NotEqual(Register(definition).Resource.Revision, tool.Resource.Revision);
            JsonElement other = JsonSerializer.SerializeToElement(new { type = "string" });
            Assert.NotEqual(
                Register(definition with { Output = other }).Resource.Revision,
                tool.Resource.Revision
            );
            File.Delete(path);
            string copy = Path.Combine(root.FullName, "copy");
            File.Copy("/usr/bin/printf", copy);
            File.SetUnixFileMode(copy, UnixFileMode.UserRead | UnixFileMode.UserExecute);
            File.CreateSymbolicLink(path, copy);
            Assert.NotEqual(tool.Resource.Revision, tool.Revision());
            string revision = tool.Revision();
            File.Delete(copy);
            File.Copy("/usr/bin/wc", copy);
            Assert.NotEqual(revision, tool.Revision());
        }
        finally
        {
            root.Delete(true);
        }
    }

    /// <summary>A fixed separator can itself be an option value.</summary>
    [Theory]
    [InlineData("--version")]
    [InlineData("@options")]
    [InlineData("bad\0argument")]
    public void RejectOptionLikeOperands(string text)
    {
        if (!OperatingSystem.IsLinux())
            return;
        var definition = new ExecutableDefinition(
            "search",
            "Search text.",
            "/usr/bin/grep",
            JsonSerializer.Deserialize<JsonElement[]>(
                """["-e","--",{"text":{"type":"string"}},"/dev/null"]"""
            )!
        );
        IRegisteredTool tool = Register(definition);
        Assert.Throws<InvalidDataException>(
            () => tool.ValidateInput(JsonSerializer.SerializeToElement(new { text }))
        );
    }

    private static ExecutableTool Register(ExecutableDefinition definition) =>
        new(new MxcProvider(new([], [])), new ProtectedValues(), 30, definition);

    /// <summary>Reject unsupported authority instead of ignoring the requested policy.</summary>
    [Fact]
    public void DefinitionCannotAddNetwork()
    {
        if (!OperatingSystem.IsLinux())
            return;
        DirectoryInfo root = Directory.CreateTempSubdirectory();
        try
        {
            File.WriteAllText(
                Path.Combine(root.FullName, "executable-tools.json"),
                """
                [{"name":"literal","description":"Print text.","network":true,
                  "executable":"/usr/bin/printf","arguments":["hello"]}]
                """
            );
            InvalidDataException error = Assert.Throws<InvalidDataException>(
                () => ExecutableDefinition.Read(root.FullName).ToArray()
            );
            Assert.Contains("executable-tools.json", error.Message);
        }
        finally
        {
            root.Delete(true);
        }
    }

    /// <summary>Reject duplicate names in the definition file.</summary>
    [Fact]
    public void DuplicateDefinitionsAreAmbiguous()
    {
        if (!OperatingSystem.IsLinux())
            return;
        DirectoryInfo root = Directory.CreateTempSubdirectory();
        try
        {
            var tool = new ExecutableDefinition("print", "Print.", "/usr/bin/printf", []);
            File.WriteAllText(
                ExecutableDefinition.FilePath(root.FullName),
                JsonSerializer.Serialize(new[] { tool, tool }, JsonSerializerOptions.Web)
            );
            InvalidDataException error = Assert.Throws<InvalidDataException>(
                () => ExecutableDefinition.Read(root.FullName)
            );
            Assert.Contains("Duplicate", error.Message);
        }
        finally
        {
            root.Delete(true);
        }
    }

    /// <summary>A failed MXC isolation probe withholds all process tools.</summary>
    [Fact]
    public void RegistrationRequiresIsolatedRuntime()
    {
        DirectoryInfo root = Directory.CreateTempSubdirectory();
        try
        {
            var home = new Mount(root.FullName, "test");
            var registry = new EnvironmentRegistry(
                [],
                new() { ["dev"] = new("dev", home, null, "none", "rev") }
            );
            File.WriteAllText(
                EnvironmentRegistry.FilePath(root.FullName),
                JsonSerializer.Serialize(registry)
            );
            File.WriteAllText(
                Path.Combine(root.FullName, "executable-tools.json"),
                """
                [{"name":"literal","description":"Print text.",
                  "executable":"/usr/bin/printf","arguments":["hello"]}]
                """
            );
            EnvironmentRegistry loaded = EnvironmentRegistry.Read(root.FullName);
            IRegisteredTool[] Tools() =>
                loaded.Load(new Catalog(), false, root.FullName).ToArray();
            if (!MxcRuntime.Supported)
                Assert.Empty(Tools());
            else if (OperatingSystem.IsLinux())
                Assert.Contains(Tools(), tool => tool.Binding == "literal");
            else
                Assert.Throws<InvalidDataException>(Tools);
        }
        finally
        {
            root.Delete(true);
        }
    }

    /// <summary>A literal argument cannot select a program or grant Shell.</summary>
    [Fact]
    public async Task SpecificToolHasItsOwnGrantAndReceipt()
    {
        if (!OperatingSystem.IsLinux())
            return;
        if (!MxcRuntime.Supported)
        {
            Assert.NotEqual("1", Environment.GetEnvironmentVariable("ORUX_NATIVE_SHELL_TEST"));
            return;
        }
        DirectoryInfo root = Directory.CreateTempSubdirectory();
        try
        {
            Mount home = StoragePaths.Inspect(root.CreateSubdirectory("home").FullName);
            var registry = new EnvironmentRegistry(
                [],
                new() { ["dev"] = new("dev", home, null, "none", "rev") }
            );
            var catalog = new Catalog();
            File.WriteAllText(
                Path.Combine(root.FullName, "executable-tools.json"),
                """
                [{"name":"literal","description":"Print a literal argument.",
                  "executable":"/usr/bin/printf",
                  "arguments":["--","%s",{"value":{"type":"string"}}]}]
                """
            );
            IRegisteredTool[] tools = registry.Load(catalog, false, root.FullName).ToArray();
            IRegisteredTool tool = tools.Single(t => t.Binding == "literal");
            IRegisteredTool shell = tools.Single(t => t.Binding == "shell");
            foreach (IRegisteredTool item in tools)
                catalog.AddResource(item.Resource, requiresExplicitGrant: true);
            catalog.Access.Configure(
                "owner",
                new HashSet<string> { "tool/literal", "environment/dev" }
            );
            using var store = new RunStore(Path.Combine(root.FullName, "store"), catalog: catalog);
            RunSession session = store.CreateSession("owner", "echo", environmentId: "dev");
            store.Admit(
                "owner",
                new("echo", catalog.Version("echo"), "hello", "k", session.SessionId, "k")
            );
            string run = store.Next()!.Value.Run.RunId;
            const string value = "a b; echo expanded && $(pwd)";
            JsonElement input = JsonSerializer.SerializeToElement(new { value });
            JsonElement result = await tool.InvokeValueAsync(input, run, store, default);
            Assert.Equal(value, result.GetProperty("stdout").GetString()!.Trim());
            JsonElement command = JsonSerializer.SerializeToElement(new { command = "pwd" });
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => shell.InvokeAsync(command, run, store, default)
            );
            ToolInvocationRecord record = Assert.Single(store.ToolInvocations("owner", run).Items);
            Assert.Equal("literal", record.Tool);
            Assert.True(record.Dispatched && record.Settled && !record.Uncertain);
            Assert.Equal("dev", record.Process?.Environment);
            Assert.Equal(0, record.Process?.ExitCode);
        }
        finally
        {
            root.Delete(true);
        }
    }
}
