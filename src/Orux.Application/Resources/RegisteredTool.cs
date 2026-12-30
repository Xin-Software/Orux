using System.Text.Json;
using System.Text.Json.Serialization;

namespace Orux.Application.Resources;

// Reserve these bindings even when their module or environment is disabled.
/// <summary>Provides built in tools operations.</summary>
public static class BuiltInTools
{
    /// <summary>Identifies shell.</summary>
    public const string Shell = "shell";
    /// <summary>Identifies service name.</summary>
    public const string ServiceName = "service_name";
    /// <summary>Identifies read artifact.</summary>
    public const string ReadArtifact = "read_artifact";
    /// <summary>Identifies store artifact.</summary>
    public const string StoreArtifact = "store_artifact";
    /// <summary>Identifies list files.</summary>
    public const string ListFiles = "list_files";
    /// <summary>Identifies read file.</summary>
    public const string ReadFile = "read_file";
    /// <summary>Identifies write file.</summary>
    public const string WriteFile = "write_file";
    /// <summary>Identifies workspace list.</summary>
    public const string WorkspaceList = "workspace_list";
    /// <summary>Identifies workspace read.</summary>
    public const string WorkspaceRead = "workspace_read";
    /// <summary>Identifies workspace search.</summary>
    public const string WorkspaceSearch = "workspace_search";
    /// <summary>Identifies workspace create.</summary>
    public const string WorkspaceCreate = "workspace_create";
    /// <summary>Identifies workspace patch.</summary>
    public const string WorkspacePatch = "workspace_patch";

    private static readonly HashSet<string> Bindings =
    [
        Shell, ServiceName, ReadArtifact, StoreArtifact, ListFiles, ReadFile, WriteFile,
        WorkspaceList, WorkspaceRead, WorkspaceSearch, WorkspaceCreate, WorkspacePatch,
    ];

    /// <summary>Checks for a reserved name.</summary>
    public static bool Reserved(string name) => Bindings.Contains(name);
}

/// <summary>Describes a registered tool and its execution contract.</summary>
/// <param name="Name">The registered tool name.</param>
/// <param name="Version">The tool revision.</param>
/// <param name="Category">The tool category.</param>
/// <param name="Implementation">The implementation kind.</param>
/// <param name="InputSchema">The schema for tool arguments.</param>
/// <param name="OutputSchema">The schema for tool results.</param>
/// <param name="Protocol">The tool invocation protocol.</param>
/// <param name="Workspace">The workspace access mode.</param>
/// <param name="Network">The network access mode.</param>
/// <param name="TimeoutSeconds">The execution timeout in seconds.</param>
/// <param name="RequiresApproval">Whether invocation requires explicit approval.</param>
/// <param name="ContractVersion">The version of the tool contract format.</param>
public sealed record ToolDescriptor(
    string Name,
    string Version,
    string Category,
    string Implementation,
    JsonElement InputSchema,
    JsonElement OutputSchema,
    string Protocol,
    string Workspace,
    string Network,
    int TimeoutSeconds,
    bool RequiresApproval = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    int ContractVersion = 2)
{
    internal bool Exposes(string path)
    {
        JsonElement schema = OutputSchema;
        foreach (string part in path.Split('.'))
            if (!schema.TryGetProperty("properties", out JsonElement properties)
                || !properties.TryGetProperty(part, out schema))
                return false;
        return true;
    }
}

/// <summary>Identifies a specific revision of a tool contract.</summary>
/// <param name="Binding">The tool binding.</param>
/// <param name="Revision">The tool revision.</param>
/// <param name="Input">The schema for tool arguments.</param>
/// <param name="Output">The schema for tool results.</param>
/// <param name="Background">Whether the tool requires a background operation.</param>
public sealed record PinnedToolContract(
    string Binding,
    string Revision,
    JsonElement Input,
    JsonElement Output,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        bool Background = false);

/// <summary>Exposes a tool registered for workflow invocation.</summary>
public interface IRegisteredTool
{
    /// <summary>Gets the identifier used to bind the tool in a workflow.</summary>
    string Binding => Resource.Id;
    /// <summary>Gets the registered resource.</summary>
    Resource Resource { get; }
    /// <summary>Gets the tool execution contract.</summary>
    ToolDescriptor Descriptor { get; }
    /// <summary>Validates the supplied arguments against the tool contract.</summary>
    void ValidateInput(JsonElement arguments);
    /// <summary>Invokes the tool and returns its serialized result.</summary>
    Task<string> InvokeAsync(
        JsonElement arguments,
        string run,
        IToolOperations ledger,
        CancellationToken cancellation);

    /// <summary>Invokes the tool and validates the JSON arguments and result.</summary>
    async Task<JsonElement> InvokeValueAsync(
        JsonElement arguments,
        string run,
        IToolOperations ledger,
        CancellationToken cancellation)
    {
        ValueSchema.Compile(Descriptor.InputSchema).Validate(arguments, Descriptor.Name + ".input");
        JsonElement result = JsonSerializer.Deserialize<JsonElement>(
            await InvokeAsync(arguments, run, ledger, cancellation));
        ValueSchema.Compile(Descriptor.OutputSchema).Validate(result, Descriptor.Name + ".output");
        return result;
    }
}

/// <summary>Adapts a compiled capability with dispatcher-managed accounting.</summary>
public sealed class NativeTool : IRegisteredTool
{
    private readonly CallValue input;
    private readonly CallValue output;
    private readonly Func<JsonElement, string, IToolOperations, CancellationToken, Task<string>>
        invoke;
    /// <inheritdoc />
    public Resource Resource { get; }
    /// <inheritdoc />
    public ToolDescriptor Descriptor { get; }

    /// <summary>Creates a native tool from a resource and its typed dispatcher.</summary>
    public NativeTool(
        Resource resource,
        CallValue input,
        CallValue output,
        string workspace,
        string network,
        Func<JsonElement, string, IToolOperations, CancellationToken, Task<string>> invoke)
    {
        this.input = input;
        this.output = output;
        this.invoke = invoke;
        Descriptor = new(
            resource.Id,
            resource.Revision,
            "general",
            "native",
            input.ToolParameters(),
            JsonSerializer.SerializeToElement(output.Schema()),
            "native",
            workspace,
            network,
            0,
            ContractVersion: 2);
        Resource = resource with { Capabilities = Descriptor };
    }

    /// <inheritdoc />
    public void ValidateInput(JsonElement arguments) => input.Validate(input.ToolInput(arguments));

    /// <inheritdoc />
    public async Task<string> InvokeAsync(
        JsonElement arguments,
        string run,
        IToolOperations ledger,
        CancellationToken cancellation)
    {
        ValidateInput(arguments);
        ledger.DemandResource(run, Resource.Type, Resource.Id);
        string result = await invoke(arguments, run, ledger, cancellation);
        string encoded = output.Type == "string" ? JsonSerializer.Serialize(result) : result;
        output.Validate(encoded);
        return encoded;
    }
}
