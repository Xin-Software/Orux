using System.Text.Json;
using Orux.Core;
using Orux.Persistence.Sqlite;
using Orux.Tools;
using Xunit;

namespace Orux.Tests;

/// <summary>Exercises a fixed executable with a real tool grant and durable dispatch.</summary>
public sealed class ExecutableToolTests
{
    /// <summary>A literal argument cannot select a program or grant Shell.</summary>
    [Fact]
    public async Task SpecificToolHasItsOwnGrantAndReceipt()
    {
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
            var provider = new MxcProvider(registry);
            var tool = new LiteralTool(provider, catalog.Secrets);
            var shell = new ShellTool(provider, catalog.Secrets, false, 30);
            catalog.AddResource(shell.Resource, requiresExplicitGrant: true);
            catalog.AddResource(tool.Resource);
            catalog.AddResource(
                new("environment", "dev", 1, "rev", "")
                {
                    Capabilities = new EnvironmentPolicy("mxc", null, "none"),
                }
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

file sealed class LiteralTool : GovernedTool
{
    private readonly MxcProvider provider;
    protected override CallValue Input { get; } = new(
        "object",
        new Dictionary<string, JsonElement>
        {
            ["value"] = JsonSerializer.SerializeToElement("string"),
        }
    );
    public override ToolDescriptor Descriptor { get; }
    public override Resource Resource { get; }

    internal LiteralTool(MxcProvider provider, ProtectedValues secrets) : base(secrets)
    {
        this.provider = provider;
        Descriptor = new(
            "literal",
            "1",
            "process",
            "mxc",
            Input.ToolParameters(),
            ProcessObservation.Schema,
            "native",
            "environment",
            "none",
            30
        );
        Resource = new("tool", "literal", 1, MxcRuntime.Digest(), "Print a literal argument.")
        {
            Capabilities = Descriptor,
        };
    }

    protected override async Task<string> Dispatch(
        JsonElement arguments,
        string run,
        IToolOperations ledger,
        string call,
        CancellationToken cancellation
    )
    {
        var executable = new Executable(
            MxcRuntime.Python,
            "-ISB",
            "-c",
            "import sys; print(sys.argv[1])",
            arguments.GetProperty("value").GetString()!
        );
        ProcessObservation result = await provider.Dispatch(
            executable,
            this,
            ledger,
            run,
            call,
            cancellation
        );
        return result.Result(ledger, run, call);
    }
}
