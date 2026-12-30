using Orux.Application.Ports;
using Orux.Application.Resources;
using Orux.Application.Workflows;
using System.Text.Json;

namespace Orux.Tools;

internal sealed class EnvironmentFiles(LiveEnvironments live, Catalog catalog) : IEnvironmentFiles
{
    private readonly Lazy<string> runtime = new(() => MxcRuntime.Digest());

    public async Task<Dictionary<string, string>> Read(
        IToolOperations ledger,
        string run,
        string? pattern,
        bool headers,
        CancellationToken cancellation)
    {
        EnvironmentRegistry registry = live.Registry;
        if (pattern == null && !registry.Environments.Values.Any(e => e.InheritGuidance))
            return [];
        EnvironmentAccess access;
        try
        {
            access = ledger.SelectedEnvironment(run);
        }
        catch (InvalidOperationException e) when (
            pattern == null && e.Message == "environment_checkout_required"
        )
        {
            return [];
        }
        Sandbox environment = registry.Environments[access.Environment];
        if (pattern == null && !environment.InheritGuidance)
            return [];
        Resource resource = catalog.Resources.Single(
            r => r.Type == "environment" && r.Id == access.Environment);
        var reader = new FileReaderTool(registry, resource, catalog.Secrets, runtime.Value);
        return await reader.Read(ledger, run, pattern, headers, cancellation);
    }
}

// The environment authorizes this fixed read operation. It is never a model tool.
internal sealed class FileReaderTool(
    EnvironmentRegistry registry,
    Resource resource,
    ProtectedValues secrets,
    string runtimeRevision) : GovernedTool(secrets)
{
    internal async Task<Dictionary<string, string>> Read(
        IToolOperations ledger,
        string run,
        string? pattern,
        bool headers,
        CancellationToken cancellation)
    {
        var files = new Dictionary<string, string>();
        int? total = null;
        do
        {
            JsonElement args = JsonSerializer.SerializeToElement(
                new
                {
                    pattern = pattern ?? "",
                    inherit = pattern == null,
                    headers,
                    offset = files.Count
                });
            JsonElement page = await InvokeValueAsync(args, run, ledger, cancellation);
            int count = page.GetProperty("total").GetInt32();
            total ??= count;
            int before = files.Count;
            foreach (JsonProperty file in page.GetProperty("files").EnumerateObject())
                files.Add(file.Name, file.Value.GetString()!);
            if (count != total || count > 64 || (before == files.Count && count != 0))
                throw ValueSchema.Error("files", "The file selection changed during loading.");
        } while (files.Count < total);
        return files;
    }

    internal override string RuntimeRevision => runtimeRevision;
    public override Resource Resource => resource;

    private static readonly CallValue Arguments = new(
        "object",
        new()
        {
            ["pattern"] = JsonSerializer.SerializeToElement("string"),
            ["inherit"] = JsonSerializer.SerializeToElement("boolean"),
            ["headers"] = JsonSerializer.SerializeToElement("boolean"),
            ["offset"] = JsonSerializer.SerializeToElement("integer"),
        });

    protected override CallValue Input => Arguments;

    public override ToolDescriptor Descriptor { get; } = new(
        "load_files",
        "1",
        "filesystem",
        "mxc",
        Arguments.ToolParameters(),
        JsonSerializer.Deserialize<JsonElement>(
            """
            {"type":"object","properties":{},"additionalProperties":true}
            """),
        "json",
        "environment",
        "none",
        30);

    protected override async Task<string> Dispatch(
        JsonElement arguments,
        string run,
        IToolOperations ledger,
        string call,
        CancellationToken cancellation)
    {
        ProcessObservation result = await new MxcProvider(registry).Dispatch(
            new FileRead(arguments),
            this,
            ledger,
            run,
            call,
            cancellation);
        if (result.ExitCode != 0 || !result.StdoutValidUtf8)
            throw ValueSchema.Error("path", "Cannot read matching UTF-8 files in the environment.");
        return result.Stdout;
    }
}
