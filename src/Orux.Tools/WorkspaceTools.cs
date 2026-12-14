using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32.SafeHandles;
using Orux.Core;

namespace Orux.Tools;

/// <summary>Resolves workspace roots and exposes tools for their contents.</summary>
public sealed class WorkspaceTools
{
    /// <summary>The maximum number of registered workspace roots.</summary>
    public const int MaximumRoots = 16;
    /// <summary>Indicates whether a workspace identifier has a valid form.</summary>
    public static bool ValidName(string name) => Regex.IsMatch(name, @"\A[a-z][a-z0-9_-]{0,47}\z");
    /// <summary>Returns the workspace registry directory for the supplied state path.</summary>
    public static string Root(string state) => Path.Combine(state, "environments");

    internal static IEnumerable<IRegisteredTool> Load(
        string state,
        Catalog catalog,
        EnvironmentRegistry registry
    )
    {
        string root = Root(state);
        if (Directory.Exists(root))
            Skills.CheckPath(root);
        string[] markers = Directory.Exists(root)
            ? Directory.EnumerateFiles(root, "*.workspace").Take(MaximumRoots + 1).ToArray()
            : [];
        if (markers.Length > MaximumRoots)
            throw new InvalidDataException(
            "Workspace limit exceeded."
        );
        var roots = new Dictionary<string, string>();
        foreach (string marker in markers)
        {
            string name = Path.GetFileNameWithoutExtension(marker);
            string revision = Encoding.ASCII.GetString(
                ContainedFile.Read(
                root,
                Path.GetFileName(
                marker
            ),
                32
            )
            );
            if (!ValidName(
                name
            ) || !Guid.TryParseExact(
                revision,
                "N",
                out _
            ))
                throw new InvalidDataException(
                "Invalid workspace registration."
            );
            string directory = Path.Combine(root, name);
            using SafeFileHandle check = ContainedFile.DirectoryHandle(directory, ".");
            roots.Add(name, directory);
            catalog.AddResource(
                new(
                "workspace",
                name,
                1,
                revision,
                "Read the selected workspace tree"
            ),
                true
            );
            catalog.AddResource(
                new(
                "workspace-write",
                name,
                1,
                revision,
                "Create files in the selected workspace"
            ),
                true
            );
        }
        foreach ((string? id, Mount? project) in registry.Projects)
        {
            roots.Add(id, project.Path);
            string revision = Convert.ToHexStringLower(
                System.Security.Cryptography.SHA256.HashData(
                    JsonSerializer.SerializeToUtf8Bytes(project)
                )
            );
            catalog.AddResource(
                new("workspace", id, 1, revision, "Read the selected project"),
                true
            );
            catalog.AddResource(
                new("workspace-write", id, 1, revision, "Write the selected project"),
                true
            );
        }
        if (roots.Count == 0)
            yield break;

        WorkspaceTool Tool(
            string name,
            string description,
            bool write,
            object properties,
            object result,
            Func<string, JsonElement, Action<int>, CancellationToken, object> invoke
        ) =>
            new(
                name,
                description,
                write,
                properties,
                result,
                roots,
                catalog.Secrets,
                invoke,
                registry
            );

        yield return Tool(
            "workspace_list",
            "List up to 64 entries in a workspace-relative directory. Use . for the root.",
            false,
            new { path = "string" },
            new
            {
                entries = new { type = "array", items = new { type = "string" } },
                truncated = "boolean"
            },
            (rootPath, args, _, _) =>
            {
                using SafeFileHandle directory = ContainedFile.DirectoryHandle(
                    rootPath,
                    args.GetProperty(
                    "path"
                ).GetString()!
                );
                string?[] names = Directory.EnumerateFileSystemEntries(
                    ContainedFile.ProcPath(
                    directory
                )
                ).Take(
                    65
                ).Select(
                    Path.GetFileName
                ).ToArray();
                GC.KeepAlive(directory);
                return new
                {
                    entries = names.Take(
                    64
                ).Order(
                    StringComparer.Ordinal
                ),
                    truncated = names.Length > 64
                };
            }
        );
        yield return Tool(
            "workspace_read",
            "Read numbered lines of a UTF-8 text file. Start at line 1 and request up to 64 lines.",
            false,
            new { path = "string", start = "number", count = "number" },
            new { text = "string", content = "string", truncated = "boolean" },
            (rootPath, args, _, _) => WorkspaceFiles.Read(rootPath, args)
        );
        yield return Tool(
            "workspace_search",
            "Find literal text in workspace files. Returns up to 24 matching lines.",
            false,
            new { query = "string" },
            new
            {
                matches = new { type = "array", items = new { type = "string" } },
                truncated = "boolean"
            },
            (rootPath, args, _, ct) => WorkspaceFiles.Search(rootPath, args, ct)
        );
        yield return Tool(
            "workspace_create",
            "Create a new UTF-8 file. The parent directory must exist.",
            true,
            new { path = "string", text = "string" },
            new { path = "string" },
            (rootPath, args, intent, ct) => WorkspaceFiles.Write(rootPath, args, intent, ct, false)
        );
        yield return Tool(
            "workspace_patch",
            "Replace one exact, unique text occurrence in a managed workspace file.",
            true,
            new { path = "string", expected = "string", replacement = "string" },
            new { path = "string" },
            (rootPath, args, intent, ct) => WorkspaceFiles.Write(rootPath, args, intent, ct, true)
        );
    }


}

file sealed class WorkspaceTool : GovernedTool
{
    protected override CallValue Input { get; }
    private readonly CallValue output;
    private readonly Dictionary<string, string> roots;
    private readonly bool write;
    private readonly EnvironmentRegistry registry;
    private readonly MxcProvider provider;
    private readonly Func<string, JsonElement, Action<int>, CancellationToken, object> invoke;
    public override ToolDescriptor Descriptor { get; }
    public override Resource Resource { get; }

    internal WorkspaceTool(
        string name,
        string description,
        bool write,
        object properties,
        object result,
        Dictionary<string, string> roots,
        ProtectedValues secrets,
        Func<string, JsonElement, Action<int>, CancellationToken, object> invoke,
        EnvironmentRegistry registry
        )
        : base(secrets)
    {
        this.roots = roots;
        this.registry = registry;
        provider = new MxcProvider(registry);
        this.write = write;
        this.invoke = invoke;
        CallValue Contract(
            object fields
        ) => new(
            "object",
            JsonSerializer.SerializeToElement(
            fields
        ).Deserialize<Dictionary<string, JsonElement>>()
        );
        Input = Contract(properties);
        output = Contract(result);
        bool direct = registry.Projects.Count > 0;
        Descriptor = new(
            name,
            "1",
            "filesystem",
            direct ? "mxc" : "native",
            Input.ToolParameters(),
            JsonSerializer.SerializeToElement(
            output.Schema()
        ),
            "native",
            write ? "write" : "read",
            "none",
            0
        );
        Resource = new("tool", name, 1, direct ? MxcRuntime.Digest() : "v1", description)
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
        string id = ledger.SelectedWorkspace(run, write);
        if (registry.Projects.ContainsKey(id))
            return await DispatchProject(id, arguments, run, ledger, call, cancellation);
        string root = roots[id];
        string value = JsonSerializer.Serialize(
            invoke(
            root,
            arguments,
            bytes => ledger.ReserveWorkspaceWrite(
            run,
            call,
            id,
            bytes
        ),
            cancellation
        )
        );
        output.Validate(value);
        return value;
    }

    private async Task<string> DispatchProject(
        string id,
        JsonElement arguments,
        string run,
        IToolOperations ledger,
        string call,
        CancellationToken cancellation
    )
    {
        if (MxcRuntime.Digest() != Resource.Revision)
            throw new InvalidDataException("tool_runtime_revision_changed");
        if (
            arguments.TryGetProperty("path", out JsonElement path)
            && (Descriptor.Name != "workspace_list" || path.GetString() != ".")
        )
            ContainedFile.Validate(path.GetString()!);
        if (write)
            ledger.ReserveWorkspaceWrite(run, call, id, 8192);
        else
            ledger.LocalIntent(run, call);
        var access = new EnvironmentAccess(
            "",
            "",
            Resource.Revision,
            id,
            write,
            false,
            ledger.WorkspaceDirectory(run)
        );
        try
        {
            ProcessObservation result = await provider.Execute(
                access,
                Descriptor.Name,
                arguments,
                Array.Empty<object>(),
                cancellation
            );
            ledger.SettleProcess(run, call, access, result.ExitCode, null);
            if (result.ExitCode != 0)
                throw new InvalidDataException("workspace_operation_failed");
            output.Validate(result.Stdout);
            return result.Stdout;
        }
        catch (SandboxFailure ex)
        {
            ledger.SettleProcess(run, call, access, null, ex.Message);
            cancellation.ThrowIfCancellationRequested();
            throw new InvalidDataException(ex.Message);
        }
    }
}


internal static class WorkspaceFiles
{
    internal static object Write(
        string rootPath,
        JsonElement args,
        Action<int> intent,
        CancellationToken ct,
        bool patch
    )
    {
        string path = args.GetProperty("path").GetString()!;
        ContainedFile.Validate(path);
        string? parent = Path.GetDirectoryName(path);
        using SafeFileHandle dir = ContainedFile.DirectoryHandle(
            rootPath,
            string.IsNullOrEmpty(
            parent
        ) ? "." : parent
        );
        string directory = ContainedFile.ProcPath(dir);
        string destination = Path.Combine(directory, Path.GetFileName(path));
        string temporary = Path.Combine(directory, ".orux-" + Guid.NewGuid().ToString("N"));
        byte[] bytes;
        UnixFileMode? mode = null;
        if (patch)
        {
            string original = new UTF8Encoding(
                false,
                true
            ).GetString(
                ContainedFile.Read(
                rootPath,
                path,
                8192
            )
            );
            string expected = args.GetProperty("expected").GetString()!;
            int pos = original.IndexOf(expected, StringComparison.Ordinal);
            if (expected.Length == 0 || pos < 0 || original.LastIndexOf(
                expected,
                StringComparison.Ordinal
            ) != pos)
                throw new InvalidDataException("workspace_patch_conflict");
            bytes = Encoding.UTF8.GetBytes(
                original[
                ..pos
            ] + args.GetProperty(
                "replacement"
            ).GetString() + original[
                (pos + expected.Length)..
            ]
            );
            mode = OperatingSystem.IsLinux() ? File.GetUnixFileMode(
                destination
            ) & (UnixFileMode)0x1ff : throw new PlatformNotSupportedException();
        }
        else
        {
            if (File.Exists(destination))
                throw new IOException("File already exists.");
            bytes = Encoding.UTF8.GetBytes(args.GetProperty("text").GetString()!);
        }
        ct.ThrowIfCancellationRequested();
        intent(bytes.Length);
        using var stream = new FileStream(
            temporary,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None
        );
        try
        {
            stream.Write(bytes);
            if (OperatingSystem.IsLinux() && mode.HasValue)
                File.SetUnixFileMode(
                stream.SafeFileHandle,
                mode.Value
            );
            stream.Flush(true);
            File.Move(temporary, destination, patch);
        }
        finally { File.Delete(temporary); }
        GC.KeepAlive(dir);
        return new { path };
    }

    internal static string Source(string state, string id) =>
        EnvironmentRegistry.Read(state).Projects.GetValueOrDefault(id)?.Path
        ?? Path.Combine(WorkspaceTools.Root(state), id);

    internal static string Snapshot(
        string state,
        string id,
        DirectoryInfo temp,
        CancellationToken cancellation
    )
    {
        string path = Path.Combine(temp.FullName, ".work");
        ContainedFile.CopyTree(Source(state, id), path, cancellation);
        return path;
    }

    internal static object Read(string rootPath, JsonElement args)
    {
        int start = args.GetProperty("start").GetInt32();
        int count = args.GetProperty("count").GetInt32();
        if (start < 1 || count is < 1 or > 64)
            throw new InvalidDataException(
            "invalid_line_range"
        );
        using var reader = new StringReader(
            new UTF8Encoding(false, true).GetString(
            ContainedFile.Read(
                rootPath,
                args.GetProperty(
                "path"
            ).GetString()!,
                1024 * 1024
            )
        )
        );
        for (int i = 1; i < start && reader.ReadLine() != null; i++) { }
        var text = new StringBuilder();
        var content = new StringBuilder();
        for (int i = 0; i < count && reader.ReadLine() is { } line; i++)
        {
            if (text.Length + line.Length > 2048)
                return new
                {
                    text = text.ToString(),
                    content = content.ToString(),
                    truncated = true
                };
            content.AppendLine(line);
            text.Append(start + i).Append(": ").AppendLine(line);
        }
        return new
        {
            text = text.ToString(),
            content = content.ToString(),
            truncated = reader.Peek() >= 0
        };
    }

    internal static object Search(string rootPath, JsonElement args, CancellationToken ct)
    {
        string query = args.GetProperty("query").GetString()!;
        if (query.Length is 0 or > 256)
            throw new InvalidDataException("invalid_search");
        var matches = new List<string>();
        int remaining = 4 * 1024 * 1024;
        bool truncated = false;
        foreach ((string Path, bool Directory) entry in ContainedFile.Walk(
            rootPath,
            ct
        ).Where(
            e => !e.Directory
        ))
        {
            byte[] bytes;
            try
            {
                bytes = ContainedFile.Read(rootPath, entry.Path, Math.Min(remaining, 1024 * 1024));
            }
            catch (Exception ex)
                when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
            {
                truncated = true;
                continue;
            }
            remaining -= bytes.Length;
            if (bytes.Contains((byte)0))
                continue;
            if (FindMatches(bytes, entry.Path, query, matches))
                return new { matches, truncated = true };
        }
        return new { matches, truncated };
    }

    private static bool FindMatches(byte[] bytes, string path, string query, List<string> matches)
    {
        using var reader = new StringReader(Encoding.UTF8.GetString(bytes));
        for (int line = 1; reader.ReadLine() is { } content; line++)
        {
            int index = content.IndexOf(query, StringComparison.Ordinal);
            if (index < 0)
                continue;
            if (matches.Count == 24)
                return true;
            string excerpt = content.Substring(index, Math.Min(content.Length - index, 100));
            matches.Add($"{path}:{line}: {excerpt}");
        }
        return false;
    }
}
