using System.Diagnostics;
using System.Text.Json;
using Orux.Core;

namespace Orux.Tools;

/// <summary>Identifies a directory by path and filesystem identity.</summary>
public sealed record Mount(string Path, string Identity);

/// <summary>Describes the grants and limits of one registered environment.</summary>
public sealed record Sandbox(
    string Id,
    Mount Home,
    string? Workspace,
    string Access,
    string Revision,
    Dictionary<string, string>? Shared = null,
    int TimeoutSeconds = 30,
    Mount[]? Programs = null
)
{
    /// <summary>Gets the environment grant under the default access policy.</summary>
    public bool GrantEnvironment { get; init; }

    /// <summary>Gets the local grant for Shell under the default access policy.</summary>
    public bool GrantShell { get; init; }

    /// <summary>Allows outbound connections from processes in this environment.</summary>
    public bool AllowNetwork { get; init; }

    /// <summary>Allows Managed Agent to use project instructions and skills.</summary>
    public bool InheritGuidance { get; init; }

    /// <summary>Allows Shell to use the service account's GitHub CLI login.</summary>
    public bool InheritGitHubAuth { get; init; }

    internal string Network => AllowNetwork ? "outbound" : "none";
}

/// <summary>Stores registered project and environment definitions.</summary>
public sealed partial record EnvironmentRegistry(
    Dictionary<string, Mount> Projects,
    Dictionary<string, Sandbox> Environments
)
{
    /// <summary>Gets the registry path for the service state directory.</summary>
    public static string FilePath(string state) =>
        Path.Combine(state, "execution-environments.json");

    /// <summary>Loads the registry and optionally checks directory identities.</summary>
    public static EnvironmentRegistry Read(string state, bool verify = true)
    {
        string path = FilePath(state);
        EnvironmentRegistry registry = File.Exists(path)
            ? JsonSerializer.Deserialize<EnvironmentRegistry>(Skills.ReadFile(path, 65536))!
            : new([], []);
        if (!verify)
            return registry;
        if (
            (registry.Environments.Count != 0 || registry.Projects.Count != 0)
            && !MxcRuntime.Supported
        )
            return new([], []);
        foreach (Mount mount in registry.Storage.Concat(registry.Programs))
            StoragePaths.ValidateDirectory(mount.Path);
        return registry;
    }

    /// <summary>Reads the filesystem identity of a directory.</summary>
    public static Mount Inspect(string path) => StoragePaths.Inspect(path);

    private IEnumerable<Mount> Storage =>
        Projects.Values.Concat(Environments.Values.Select(e => e.Home));

    private IEnumerable<Mount> Programs =>
        Environments.Values.SelectMany(e => e.Programs ?? []);

    /// <summary>Rejects overlapping and protected directory grants.</summary>
    public void ValidateNew(Mount mount, string state, string config, string? replace = null)
    {
        ValidateHostPath(mount.Path, state, config);
        CheckOverlap(
            mount,
            Projects.Values.Concat(
                Environments.Values.Where(e => e.Id != replace).Select(e => e.Home)
            ).Concat(Programs)
        );
    }

    /// <summary>Checks read-only program directories against private and mutable storage.</summary>
    public void ValidatePrograms(
        Mount[] programs,
        string state,
        string config,
        Mount home
    )
    {
        List<Mount> mounts = [];
        foreach (Mount mount in programs)
        {
            if (!OperatingSystem.IsLinux())
                throw new InvalidDataException("Program directories require Linux MXC.");
            ValidateHostPath(mount.Path, state, config, program: true);
            CheckOverlap(mount, Storage.Append(home).Concat(mounts));
            mounts.Add(mount);
        }
    }

    private static void CheckOverlap(Mount mount, IEnumerable<Mount> existing)
    {
        foreach (Mount known in existing)
            if (Below(mount.Path, known.Path) || Below(known.Path, mount.Path)
                || mount.Identity == known.Identity)
                throw new InvalidDataException("Overlapping or duplicate storage.");
    }

    private static bool Below(string path, string parent) =>
            path.Equals(
                parent,
                OperatingSystem.IsWindows()
                    ? StringComparison.OrdinalIgnoreCase
                    : StringComparison.Ordinal
            )
            || path.StartsWith(
                Path.TrimEndingDirectorySeparator(parent) + Path.DirectorySeparatorChar,
                OperatingSystem.IsWindows()
                    ? StringComparison.OrdinalIgnoreCase
                    : StringComparison.Ordinal
            );
    private static void ValidateHostPath(
        string path,
        string state,
        string config,
        bool program = false
    )
    {
        string[] protectedPaths =
        [
            state,
            config,
            AppContext.BaseDirectory.TrimEnd('/'),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".ssh"),
        ];
        string user = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (
            OperatingSystem.IsWindows()
            && new[]
            {
                user,
                Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Path.GetDirectoryName(Environment.GetEnvironmentVariable("ORUX_PYTHON")),
            }
                .OfType<string>()
                .Any(
                    p =>
                    p.Length > 0 && (Below(p, path) || p != user && Below(path, p))
                )
        )
            throw new InvalidDataException("Protected Windows path.");
        bool credentials = new[]
            {
                ".aws",
                ".azure",
                ".gnupg",
                ".docker",
                ".kube",
                ".config",
                ".local/share/keyrings",
            }.Any(name => Below(path, Path.Combine(user, name)));
        if (credentials
            || path == Path.GetPathRoot(path)
            || path.Any(char.IsControl)
            || path == Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
        )
            throw new InvalidDataException("Protected host path.");
        if (ProtectedSystemPath(path, program))
            throw new InvalidDataException("Protected system path.");
        if (protectedPaths.Any(p => Below(path, p) || Below(p, path)))
            throw new InvalidDataException("Protected host path.");
    }

    private static bool ProtectedSystemPath(string path, bool program)
    {
        if (Below(path, "/usr"))
            return !program || !path.StartsWith("/usr/local/", StringComparison.Ordinal);
        return new[] { "/proc", "/etc", "/dev", "/sys", "/run", "/boot", "/root" }
            .Any(p => Below(path, p));
    }

    internal IEnumerable<IRegisteredTool> Load(
        Catalog catalog,
        bool approval,
        string state,
        ProtectedValues? secrets = null
    )
    {
        if (Environments.Count == 0)
            yield break;
        foreach (Sandbox env in Environments.Values)
        {
            var policy = new EnvironmentPolicy(
                "mxc",
                env.Workspace,
                env.Access,
                env.Network,
                Runtime: MxcRuntime.Shell + ", Python 3",
                Shared: env.Shared,
                TimeoutSeconds: env.TimeoutSeconds
            );
            catalog.AddResource(
                new(
                    "environment",
                    env.Id,
                    1,
                    env.Revision,
                    env.InheritGitHubAuth
                        ? "Shell inherits the server account’s GitHub CLI authentication."
                        : "Persistent Python and shell environment"
                )
                {
                    Capabilities = policy,
                },
                true
            );
        }
        int maximum = Environments.Values.Max(e => e.TimeoutSeconds);
        var provider = new MxcProvider(this, state, catalog.Access.BrainCommands as BrainCommands);
        var shell = new ShellTool(approval, maximum);
        yield return new ExecutableTool(provider, secrets ?? catalog.Secrets, maximum, shell);
        foreach (ExecutableDefinition definition in ExecutableDefinition.Read(state))
            yield return new ExecutableTool(
                provider,
                secrets ?? catalog.Secrets,
                maximum,
                definition
            );
    }
}

internal static class StoragePaths
{
    internal static void ValidateDirectory(string path)
    {
        if (
            !Path.IsPathFullyQualified(path)
            || Path.GetFullPath(path) != path
            || path.Any(char.IsControl)
        )
            throw new InvalidDataException("Expected a canonical local directory.");
        if (
            MxcRuntime.Windows
            && (
                path.StartsWith(@"\\", StringComparison.Ordinal)
                || path.AsSpan(2).Contains(':')
                || new DriveInfo(Path.GetPathRoot(path)!).DriveType != DriveType.Fixed
            )
        )
            throw new InvalidDataException("Expected an absolute path on a local fixed drive.");
        for (var dir = new DirectoryInfo(path); dir != null; dir = dir.Parent)
            if (!dir.Exists || dir.Attributes.HasFlag(FileAttributes.ReparsePoint))
                throw new InvalidDataException("Missing or aliased directory.");
    }

    // Only at offline registration. A bind mount exposes pre-existing hard
    // links and sockets, even if the other pathname is outside the grant.
    internal static Mount Inspect(string path)
    {
        ValidateDirectory(path);
        var info = new ProcessStartInfo(MxcRuntime.Python)
        {
            RedirectStandardOutput = true,
            UseShellExecute = false,
        };
        info.Environment.Clear();
        if (MxcRuntime.Windows)
            info.Environment["SystemRoot"] = Environment.GetFolderPath(
                Environment.SpecialFolder.Windows
            );
        info.ArgumentList.Add("-ISB");
        info.ArgumentList.Add(Path.Combine(MxcRuntime.Library, "register.py"));
        info.ArgumentList.Add(path);
        using Process child = Process.Start(info)!;
        string output = child.StandardOutput.ReadToEnd();
        child.WaitForExit();
        if (child.ExitCode != 0)
            throw new InvalidDataException("Storage inspection unavailable.");
        JsonElement result = JsonSerializer.Deserialize<JsonElement>(output);
        if (result.TryGetProperty("error", out JsonElement error))
            throw new InvalidDataException(
                $"Storage check failed for {path}: {error.GetString()}."
            );
        return new(path, result.GetProperty("identity").GetString()!);
    }

    internal static string Descendant(string root, string relative)
    {
        if (!EnvironmentPolicy.ValidLocation(relative))
            throw new InvalidDataException("Invalid relative directory.");
        string path = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
        ValidateDirectory(path);
        return path;
    }

}
