using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Orux.Core;
using Tomlyn;
using Tomlyn.Syntax;

namespace Orux.Tools;

internal static class PackageManifest
{
    internal sealed record Identity(
        string Name,
        string Description,
        string Version,
        string Category = "general"
    );

    internal sealed record Execution(
        string Executable,
        string[] Arguments,
        string Protocol,
        int TimeoutSeconds = 8,
        string? Script = null,
        string? StdinField = null
    );

    internal sealed record Permissions(string Workspace, string Network, bool Approval = false);

    internal sealed record Manifest(
        int SchemaVersion,
        Identity Tool,
        Execution Execution,
        Permissions Permissions,
        CallValue Input,
        CallValue? Output
    );

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    internal static Manifest Parse(byte[] bytes)
    {
        if (bytes.Length > 16384)
            throw new InvalidDataException("Manifest exceeds 16 KiB.");
        DocumentSyntax document = Toml.Parse(new UTF8Encoding(false, true).GetString(bytes));
        if (document.HasErrors)
            throw new InvalidDataException(
                $"Invalid tool TOML at {document.Diagnostics.First().Span.Start}."
            );
        try
        {
            return JsonSerializer
                    .SerializeToElement(document.ToModel())
                    .Deserialize<Manifest>(Options)
                ?? throw new InvalidDataException("Missing tool manifest.");
        }
        catch (JsonException error)
        {
            throw new InvalidDataException($"Invalid tool manifest field {error.Path}.");
        }
    }

    internal static ToolSnapshot Pin(ToolSnapshot snapshot, IReadOnlyList<TypeRevision> types)
    {
        Manifest manifest = Parse(snapshot.Manifest);
        Dictionary<string, JsonElement> definitions = NamedTypes.Definitions(types);
        string[] dependencies = NamedTypes.Dependencies(
            types,
            new[] { manifest.Input?.Contract, manifest.Output?.Contract }.OfType<JsonElement>()
        );
        return snapshot with
        {
            TypeDependencies = dependencies.Length == 0 ? null : dependencies,
            PinnedInput = manifest.Input?.Contract != null ? manifest.Input.Pin(definitions) : null,
            PinnedOutput =
                manifest.Output?.Contract != null ? manifest.Output.Pin(definitions) : null,
        };
    }

    internal static ToolSnapshot CreateSnapshot(byte[] bytes, Func<string, byte[]> read)
    {
        Execution exec =
            Parse(bytes).Execution ?? throw new InvalidDataException("Missing execution table.");
        string? file = EntryFile(exec);
        string? digest = exec.Executable.StartsWith("./", StringComparison.Ordinal)
            ? null
            : SystemDigest(exec.Executable);
        return new(bytes, file == null ? null : read(file), digest, ContractVersion: 2);
    }

    internal static string? EntryFile(Execution exec)
    {
        if (string.IsNullOrEmpty(exec.Executable))
            throw new InvalidDataException("Missing execution.executable.");
        bool local = exec.Executable.StartsWith("./", StringComparison.Ordinal);
        string? file = local ? exec.Executable[2..] : exec.Script;
        if (local && exec.Script != null || file != null && !ValidFile(file))
            throw new InvalidDataException(
                "Use one plain package filename as script or ./executable."
            );
        return file;
    }

    internal static string SystemDigest(string executable)
    {
        if (!OperatingSystem.IsLinux())
            throw new PlatformNotSupportedException();
        string path = "/usr/bin/" + executable;
        if (
            !ValidFile(executable)
            || !File.Exists(path)
            || !File.GetUnixFileMode(path).HasFlag(UnixFileMode.OtherExecute)
        )
            throw new InvalidDataException("Required executable is unavailable in /usr/bin.");
        using FileStream source = File.OpenRead(path);
        return Convert.ToHexStringLower(SHA256.HashData(source));
    }

    private static bool ValidFile(string value) =>
        Regex.IsMatch(value, @"\A[a-zA-Z0-9][a-zA-Z0-9_.-]{0,63}\z");

    internal static void Validate(Manifest manifest)
    {
        const string invalid =
            "Invalid schema version, tool identity, permissions or input contract.";
        if (
            manifest is not { SchemaVersion: 1, Tool: not null, Execution: not null }
            || manifest.Permissions is not { Workspace: "none" or "read", Network: "none" }
        )
            throw new InvalidDataException(invalid);
        if (
            manifest.Input == null
            || !manifest.Input.ObjectParameters()
            || !ValidIdentity(manifest.Tool)
        )
            throw new InvalidDataException(invalid);
        ValidateExecution(manifest.Execution);
    }

    private static bool ValidIdentity(Identity tool)
    {
        if (
            tool.Name == null
            || !Regex.IsMatch(tool.Name, @"\A[a-z][a-z0-9_]{0,47}\z")
            || tool.Version == null
            || !ValidFile(tool.Version)
        )
            return false;
        return !string.IsNullOrWhiteSpace(tool.Description)
            && tool.Description.Length <= 512
            && !string.IsNullOrWhiteSpace(tool.Category)
            && tool.Category.Length <= 64;
    }

    private static void ValidateExecution(Execution exec)
    {
        static bool ValidArguments(string[] args) =>
            args is { Length: <= 32 }
            && !args.Any(a => a == null || a.Length > 512 || a.Contains('\0'));
        if (
            exec.Protocol is not ("command" or "json-stdio")
            || exec.TimeoutSeconds is < 1 or > 30
            || !ValidArguments(exec.Arguments)
            || string.IsNullOrEmpty(exec.Executable)
        )
            throw new InvalidDataException(
                "Invalid protocol, timeout, arguments or missing /usr/bin executable."
            );
    }

    internal static void ValidateContracts(Execution exec, CallValue input, CallValue? output)
    {
        input.CheckSchema();
        if (
            exec.StdinField != null
            && (
                exec.Protocol != "command"
                || !input.Exposes(exec.StdinField)
                || exec.StdinField.Contains('.')
            )
        )
            throw new InvalidDataException("stdin_field must name a declared command input.");
        ValidateMappings(exec, input);
        if (
            exec.Protocol == "json-stdio" && output == null
            || exec.Protocol == "command" && output != null
        )
            throw new InvalidDataException(
                "Declare output for json-stdio. Command results use the platform contract."
            );
        output?.CheckSchema();
    }

    private static void ValidateMappings(Execution exec, CallValue input)
    {
        bool positional = false;
        foreach (string argument in exec.Arguments)
        {
            if (argument == "--")
                positional = true;
            if (
                argument.StartsWith('$')
                && (!positional || !input.Exposes(argument[1..]) || argument.Contains('.'))
            )
                throw new InvalidDataException(
                    "Mapped arguments require a declared field and "
                        + "the executable's -- end-of-options delimiter."
                );
        }
    }
}
