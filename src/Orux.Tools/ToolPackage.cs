using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Orux.Core;
using static Orux.Tools.PackageManifest;

namespace Orux.Tools;

/// <summary>Captures the installed tool manifest and its optional entry file.</summary>
/// <param name="Manifest">The manifest bytes.</param>
/// <param name="Script">The optional entry file bytes.</param>
/// <param name="ExecutableDigest">The digest of a system executable, when used.</param>
/// <param name="PinnedInput">The input contract with named type references pinned.</param>
/// <param name="PinnedOutput">The output contract with named type references pinned.</param>
/// <param name="TypeDependencies">The referenced named type revisions.</param>
/// <param name="ContractVersion">The snapshot contract version.</param>
public sealed record ToolSnapshot(
    byte[] Manifest,
    byte[]? Script,
    string? ExecutableDigest,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        CallValue? PinnedInput = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        CallValue? PinnedOutput = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        string[]? TypeDependencies = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        int ContractVersion = 2
);

/// <summary>Loads and invokes a registered tool package under the configured limits.</summary>
public sealed class ToolPackage : GovernedTool
{
    private readonly Manifest manifest;
    private readonly byte[]? script;
    private readonly string? executableDigest;
    private readonly string? entryFile;
    private readonly string? state;
    private readonly SandboxLimits limits;

    /// <summary>Gets the pinned input contract from the tool manifest.</summary>
    protected override CallValue Input => manifest.Input;

    /// <summary>Gets the execution descriptor for the installed tool.</summary>
    public override ToolDescriptor Descriptor { get; }

    /// <summary>Gets the resource representing the installed tool revision.</summary>
    public override Resource Resource { get; }

    /// <summary>Reads a tool snapshot from a local package directory.</summary>
    public static ToolSnapshot ReadPackage(string directory) =>
        CreateSnapshot(
            ContainedFile.Read(directory, "tool.toml", 16384),
            file => ContainedFile.Read(directory, file, 65536)
        );

    /// <summary>Builds a snapshot from the uploaded manifest and optional entry file.</summary>
    public static ToolSnapshot FromUpload(byte[] manifest, string? filename, byte[]? implementation)
    {
        ToolSnapshot snapshot = CreateSnapshot(
            manifest,
            file =>
                file == filename && implementation != null
                    ? implementation
                    : throw new InvalidDataException(
                        $"Select the implementation file named {file}."
                    )
        );
        if (snapshot.Script == null && (filename != null || implementation != null))
            throw new InvalidDataException(
                "This manifest does not declare an implementation file."
            );
        return snapshot;
    }

    /// <summary>Pins named type references in the tool contracts.</summary>
    public static ToolSnapshot Pin(ToolSnapshot snapshot, IReadOnlyList<TypeRevision> types) =>
        PackageManifest.Pin(snapshot, types);

    internal static string SystemDigest(string executable) =>
        PackageManifest.SystemDigest(executable);

    /// <summary>Loads and validates the installed snapshot for invocation.</summary>
    public ToolPackage(
        ToolSnapshot snapshot,
        ProtectedValues secrets,
        SemaphoreSlim slot,
        string? state = null,
        SandboxLimits? sandbox = null
    )
        : base(secrets, slot)
    {
        if (!OperatingSystem.IsLinux())
            throw new PlatformNotSupportedException();
        if (snapshot.ContractVersion != 2)
            throw new InvalidDataException("Unsupported tool contract version.");
        this.state = state;
        limits = sandbox ?? new();
        manifest = Parse(snapshot.Manifest);
        manifest = manifest with
        {
            Input = snapshot.PinnedInput ?? manifest.Input,
            Output = snapshot.PinnedOutput ?? manifest.Output,
        };
        Validate(manifest);
        Execution exec = manifest.Execution;
        entryFile = EntryFile(exec);
        executableDigest = snapshot.ExecutableDigest;
        if (
            (
                exec.Executable.StartsWith("./", StringComparison.Ordinal)
                    ? null
                    : SystemDigest(exec.Executable)
            ) != executableDigest
        )
            throw new InvalidDataException(
                "Installed executable changed. Validate and register a new tool revision."
            );
        if ((entryFile == null) != (snapshot.Script == null) || snapshot.Script?.Length > 65536)
            throw new InvalidDataException("Invalid package script.");
        ValidateContracts(exec, manifest.Input, manifest.Output);
        script = snapshot.Script?.ToArray();
        (Descriptor, Resource) = PackageRegistration.Describe(manifest, snapshot);
    }

    /// <summary>Invokes the installed tool and returns its serialized result.</summary>
    protected override async Task<string> Dispatch(
        JsonElement arguments,
        string run,
        IToolOperations ledger,
        string call,
        CancellationToken cancellation
    )
    {
        Execution exec = manifest.Execution;
        string[] argv = exec.Arguments.Select(a => ResolveArgument(a, exec, arguments)).ToArray();
        string stdin =
            exec.StdinField == null
                ? arguments.GetRawText()
                : arguments.GetProperty(exec.StdinField).ToString();
        if (executableDigest != null && SystemDigest(exec.Executable) != executableDigest)
            throw new InvalidDataException("tool_runtime_revision_changed");
        var command = new CommandDefinition(
            Descriptor.Name,
            executableDigest == null ? "/tool/" + entryFile : "/usr/bin/" + exec.Executable,
            argv,
            "none"
        );
        DirectoryInfo temp = Directory.CreateTempSubdirectory("orux-tool-");
        string result;
        try
        {
            string? scriptPath = await PrepareScript(temp, cancellation);
            string? workspace = SelectWorkspace(ledger, run);
            string? directory = workspace == null
                ? null
                : WorkspaceFiles.Snapshot(state!, workspace, temp, cancellation);
            ProcessObservation observed = await PackageProcess.Execute(
                command,
                exec,
                directory,
                workspace,
                scriptPath,
                stdin,
                limits,
                ledger,
                run,
                call,
                cancellation
            );
            if (exec.Protocol == "command")
                result = observed.Result(ledger, run, call);
            else
            {
                if (observed.Stderr.Length > 0)
                    ledger.StoreToolArtifact(run, call, observed.Stderr);
                if (observed.ExitCode != 0)
                    throw new InvalidDataException("tool_process_failed");
                // The common boundary validates the JSON returned by every implementation.
                return observed.Stdout.Trim(' ', '\t', '\r', '\n');
            }
        }
        finally
        {
            ledger.Previews.Clear(run, call);
            temp.Delete(true);
        }
        return result;
    }

    private static string ResolveArgument(string value, Execution exec, JsonElement arguments)
    {
        if (value.StartsWith('$'))
            return arguments.GetProperty(value[1..]).ToString();
        return value == exec.Script ? "/tool/" + value : value;
    }

    private async Task<string?> PrepareScript(DirectoryInfo temp, CancellationToken cancellation)
    {
        string? scriptPath = entryFile == null ? null : Path.Combine(temp.FullName, entryFile);
        if (scriptPath != null)
            await File.WriteAllBytesAsync(scriptPath, script!, cancellation);
        if (scriptPath != null && executableDigest == null && OperatingSystem.IsLinux())
            File.SetUnixFileMode(scriptPath, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        return scriptPath;
    }

    private string? SelectWorkspace(IToolOperations ledger, string run)
    {
        if (manifest.Permissions.Workspace != "read")
            return null;
        string selected = ledger.SelectedWorkspace(run, false);
        if (ledger.WorkspaceDirectory(run) != null)
            throw new InvalidOperationException("tool_requires_full_workspace");
        return selected;
    }
}

file static class PackageRegistration
{
    internal static (ToolDescriptor, Resource) Describe(Manifest manifest, ToolSnapshot snapshot)
    {
        Identity tool = manifest.Tool;
        Execution exec = manifest.Execution;
        Permissions permissions = manifest.Permissions;
        CallValue input = manifest.Input;
        CallValue? output = manifest.Output;
        var descriptor = new ToolDescriptor(
            tool.Name,
            tool.Version,
            tool.Category,
            "external-process",
            input.ToolParameters(),
            output == null
                ? ProcessObservation.Schema
                : JsonSerializer.SerializeToElement(output.Schema()),
            exec.Protocol,
            permissions.Workspace,
            permissions.Network,
            exec.TimeoutSeconds,
            permissions.Approval,
            snapshot.ContractVersion
        );
        string revision = Convert.ToHexStringLower(
            SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(snapshot))
        );
        var resource = new Resource("tool", tool.Name, 1, revision, tool.Description)
        {
            Capabilities = descriptor,
        };
        return (descriptor, resource);
    }
}

file static class PackageProcess
{
    internal static async Task<ProcessObservation> Execute(
        CommandDefinition command,
        Execution exec,
        string? directory,
        string? workspace,
        string? scriptPath,
        string stdin,
        SandboxLimits limits,
        IToolOperations ledger,
        string run,
        string call,
        CancellationToken cancellation
    )
    {
        long sequence = 0;
        return await SandboxProcess.RunProcess(
            directory,
            command,
            stdin,
            cancellation,
            new SandboxCall(ledger, run, call, workspace),
            exec.TimeoutSeconds,
            scriptPath,
            exec.Protocol == "command" ? 32768 : Capacity.Current.ToolBytes,
            packaged: true,
            limits: limits,
            preview: exec.Protocol == "command"
                ? text =>
                    ledger.Previews.Update(
                        run,
                        call,
                        Interlocked.Increment(ref sequence),
                        text,
                        process: true
                    )
                : null
        );
    }
}
