using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Mxc.Sdk.V1;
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
    int TimeoutSeconds = 30
);

/// <summary>Stores registered project and environment definitions.</summary>
public sealed record EnvironmentRegistry(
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
        foreach (
            Mount? mount in registry.Projects.Values.Concat(
                registry.Environments.Values.Select(e => e.Home)
            )
        )
            StoragePaths.ValidateDirectory(mount.Path);
        return registry;
    }

    /// <summary>Reads the filesystem identity of a directory.</summary>
    public static Mount Inspect(string path) => StoragePaths.Inspect(path);

    /// <summary>Rejects overlapping and protected directory grants.</summary>
    public void ValidateNew(Mount mount, string state, string config, string? replace = null)
    {
        ValidateHostPath(mount.Path, state, config);
        foreach (Mount known in Projects.Values.Concat(
            Environments.Values.Where(e => e.Id != replace).Select(e => e.Home)
        ))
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
    private static void ValidateHostPath(string path, string state, string config)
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
        if (protectedPaths.Any(p => Below(path, p) || Below(p, path))
            || new[] { "/usr", "/proc", "/etc", "/dev", "/sys", "/run", "/boot", "/root" }.Any(
                p =>
                Below(path, p)
            )
        )
            throw new InvalidDataException("Protected host path.");
    }

    internal IEnumerable<IRegisteredTool> Load(Catalog catalog, bool approval)
    {
        if (Environments.Count == 0)
            yield break;
        foreach (Sandbox env in Environments.Values)
        {
            var policy = new EnvironmentPolicy(
                "mxc",
                env.Workspace,
                env.Access,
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
                    "Persistent Python and shell environment"
                )
                {
                    Capabilities = policy,
                },
                true
            );
        }
        yield return new ShellTool(
            new MxcProvider(this),
            catalog.Secrets,
            approval,
            Environments.Values.Max(e => e.TimeoutSeconds)
        );
    }
}

internal interface IExecutionEnvironmentProvider
{
    Task<ProcessObservation> Execute(
        EnvironmentAccess access,
        string tool,
        JsonElement args,
        object contracts,
        CancellationToken cancellation
    );
}

internal static class MxcRuntime
{
    internal static readonly string Script = Path.Combine(
        AppContext.BaseDirectory,
        "runtime",
        "launch.py"
    );

    internal static string Digest(bool approval = false)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(BitConverter.GetBytes(approval));
        hash.AppendData(
            System.Text.Encoding.UTF8.GetBytes(
                typeof(MxcContainer).Assembly.FullName! + Platform + Python
            )
        );
        foreach (
            string file in Directory
                .GetFiles(Path.GetDirectoryName(Script)!, "*.py", SearchOption.AllDirectories)
                .Order(StringComparer.Ordinal)
        )
        {
            hash.AppendData(
                System.Text.Encoding.UTF8.GetBytes(
                    Path.GetRelativePath(Path.GetDirectoryName(Script)!, file)
                )
            );
            hash.AppendData(SHA256.HashData(Skills.ReadFile(file, 65536)));
        }
        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    internal static bool Windows => OperatingSystem.IsWindows();
    internal static string Shell => Windows ? "PowerShell" : "Bash";
    internal static string Platform => Windows ? "Windows" : "Linux";
    internal static string Library => Path.Combine(AppContext.BaseDirectory, "runtime");
    internal static string Python =>
        Windows ? Environment.GetEnvironmentVariable("ORUX_PYTHON") ?? "" : "/usr/bin/python3";
    private static readonly Lazy<bool> Available = new(
        () =>
    {
        if (
            !(Windows || OperatingSystem.IsLinux())
            || !Path.IsPathFullyQualified(Python)
            || !File.Exists(Python)
        )
            return false;
        try
        {
            ContainerRequest request =
                Request(Path.Combine(Library, "probe.py"), Library, null, false, null);
            if (Windows && MxcContainer.Probe(request).Tier == null)
                return false;
            using MxcProcess probe = MxcContainer.Spawn(request);
            probe.StandardInput?.Dispose();
            WaitResult result = probe.Wait();
            return result.ExitCode == 0 && !result.TimedOut;
        }
        catch (Exception)
        {
            return false;
        }
    }
    );
    internal static bool Supported => Available.Value;

    internal static ContainerRequest Request(
        string script,
        string cwd,
        string? project,
        bool write,
        string? home,
        Dictionary<string, string>? shared = null,
        int seconds = 30
    )
    {
        var fs = new FilesystemPolicy();
        fs.ReadonlyPaths.Add(Library);
        if (project != null)
            (write ? fs.ReadwritePaths : fs.ReadonlyPaths).Add(project);
        if (home != null)
            fs.ReadwritePaths.Add(home);
        foreach ((string? path, string? mode) in shared ?? [])
            (write && mode == "write" ? fs.ReadwritePaths : fs.ReadonlyPaths).Add(path);
        Dictionary<string, string> environment = [];
        if (Windows)
        {
            fs.ReadonlyPaths.Add(Path.GetDirectoryName(Python)!);
            environment["SystemRoot"] = Environment.GetFolderPath(
                Environment.SpecialFolder.Windows
            );
        }
        else
        {
            foreach (
                string path in new[] { "/etc", "/run", "/var", "/usr/local" }
                    .Where(Directory.Exists)
            )
                fs.DeniedPaths.Add(path);
        }
        return new($"\"{Python}\" -ISB \"{script}\"")
        {
            Containment = Windows
                ? new Containment.ProcessContainer()
                : new Containment.Bubblewrap(),
            WorkingDirectory = cwd,
            TimeoutMs = checked((uint)seconds * 1000),
            Filesystem = fs,
            Network = new NetworkPolicy(),
            Environment = environment,
            InheritDefaultEnvironment = false,
        };
    }

}

internal sealed class MxcProvider(EnvironmentRegistry registry) : IExecutionEnvironmentProvider
{
    public async Task<ProcessObservation> Execute(
        EnvironmentAccess access,
        string tool,
        JsonElement args,
        object contracts,
        CancellationToken cancellation
    )
    {
        LaunchPaths paths = PrepareLaunch(tool, access);
        string cwd = paths.Workspace ?? paths.Home!.Path;
        var snapshot = new
        {
            sessionId = access.Session,
            environmentId = access.Environment,
            workspace = paths.Workspace,
            shared = paths.Shared,
            timeoutSeconds = paths.Seconds,
            home = paths.Home?.Path ?? (MxcRuntime.Windows ? null : "/tmp"),
            platform = MxcRuntime.Platform,
            shell = MxcRuntime.Shell,
            workingDirectory = cwd,
            access = paths.Mode,
            access.PotentiallyModified,
            contracts,
        };
        byte[] payload = JsonSerializer.SerializeToUtf8Bytes(
            new
            {
                tool,
                args,
                snapshot,
                projectIdentity = access.Subdirectory == null ? paths.Project?.Identity : null,
                homeIdentity = paths.Home?.Identity,
            },
            JsonSerializerOptions.Web
        );
        if (payload.Length > 60000)
            throw new SandboxFailure("request_limit");
        ContainerRequest request = MxcRuntime.Request(
            MxcRuntime.Script,
            cwd,
            paths.Workspace,
            access.Write,
            paths.Home?.Path,
            paths.Shared,
            paths.Seconds
        );
        return await MxcExecution.Run(request, payload, paths.Seconds, cancellation);
    }

    private sealed record LaunchPaths(
        Mount? Home,
        Mount? Project,
        string? Workspace,
        Dictionary<string, string> Shared,
        string Mode,
        int Seconds
    );

    private LaunchPaths PrepareLaunch(string tool, EnvironmentAccess access)
    {
        Sandbox? env = tool == "shell" ? registry.Environments[access.Environment] : null;
        if (env != null && env.Revision != access.Revision)
            throw new InvalidDataException("environment_revision_changed");
        Mount? project = access.Workspace == null ? null : registry.Projects[access.Workspace];
        string mode = access.Write ? "write" : "read";
        if (project == null)
            mode = "none";
        Mount? home = env != null && env.Access == mode ? env.Home : null;
        int seconds = env?.TimeoutSeconds ?? 30;
        if (seconds is < 1 or > 600)
            throw new SandboxFailure("invalid_environment_timeout");
        (string? workspace, Dictionary<string, string> shared) =
            ResolvePaths(project, ref home, access, env);
        return new(home, project, workspace, shared, mode, seconds);
    }

    private static (string? Workspace, Dictionary<string, string> Shared) ResolvePaths(
        Mount? project,
        ref Mount? home,
        EnvironmentAccess access,
        Sandbox? env
    )
    {
        Dictionary<string, string> shared = [];
        string? workspace = project?.Path;
        try
        {
            if (home != null)
                StoragePaths.ValidateDirectory(home.Path);
            if (access.Subdirectory is { } relative)
            {
                if (project == null)
                    throw new SandboxFailure("invalid_child_directory");
                workspace = StoragePaths.Descendant(project.Path, relative);
                home = null;
                foreach ((string? directory, string? permission) in env?.Shared ?? [])
                {
                    string path = StoragePaths.Descendant(project.Path, directory);
                    if (
                        Path.GetRelativePath(path, workspace).Split(Path.DirectorySeparatorChar)[0]
                            != ".."
                        || Path.GetRelativePath(workspace, path).Split(Path.DirectorySeparatorChar)[
                            0
                        ] != ".."
                    )
                        throw new SandboxFailure("overlapping_shared_directory");
                    shared.Add(path, access.Write ? permission : "read");
                }
            }
            else if (workspace != null)
                StoragePaths.ValidateDirectory(workspace);
        }
        catch (InvalidDataException)
        {
            throw new SandboxFailure("invalid_storage_path");
        }
        return (workspace, shared);
    }
}

file static class MxcExecution
{
    internal static async Task<ProcessObservation> Run(
        ContainerRequest request,
        byte[] payload,
        int seconds,
        CancellationToken cancellation
    )
    {
        cancellation.ThrowIfCancellationRequested();
        var timer = Stopwatch.StartNew();
        using MxcProcess process = MxcContainer.Spawn(request);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(seconds));
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(
            cancellation,
            deadline.Token
        );
        using CancellationTokenRegistration signal = stop.Token.Register(
            () =>
        {
            try
            {
                process.Kill();
            }
            catch (Exception)
            { /* Wait and pipe closure still required. */
            }
        }
        );
        bool overflow = false;
        async Task<string> Read(Stream stream)
        {
            byte[] bytes = new byte[32769];
            int count = await stream.ReadAtLeastAsync(bytes, bytes.Length, false);
            if (count == bytes.Length)
            {
                overflow = true;
                stop.Cancel();
                await stream.CopyToAsync(Stream.Null);
            }
            return System.Text.Encoding.UTF8.GetString(bytes, 0, count);
        }
        Task<string> stdout = Read(process.StandardOutput!);
        Task<string> stderr = Read(process.StandardError!);
        try
        {
            using Stream stdin = process.StandardInput!;
            await stdin.WriteAsync(payload);
        }
        catch (Exception)
        {
            stop.Cancel();
            await process.WaitAsync();
            await Task.WhenAll(stdout, stderr);
            throw;
        }
        WaitResult result = await process.WaitAsync();
        await Task.WhenAll(stdout, stderr);
        if (cancellation.IsCancellationRequested)
            throw new SandboxFailure("cancelled");
        if (overflow)
            throw new SandboxFailure("output_limit");
        if (result.TimedOut || deadline.IsCancellationRequested)
            throw new SandboxFailure("timeout");
        return new(result.ExitCode, await stdout, await stderr, timer.ElapsedMilliseconds);
    }
}

internal sealed class SandboxFailure(string reason) : Exception(reason);

internal sealed class ShellTool : GovernedTool
{
    private static readonly CallValue Arguments = new(
        "object",
        new Dictionary<string, JsonElement>
        {
            { "command", JsonSerializer.SerializeToElement("string") },
        }
    );
    private readonly IExecutionEnvironmentProvider provider;
    protected override CallValue Input => Arguments;
    public override ToolDescriptor Descriptor { get; }
    public override Resource Resource { get; }

    internal ShellTool(
        IExecutionEnvironmentProvider provider,
        ProtectedValues secrets,
        bool approval,
        int maximum
    )
        : base(secrets)
    {
        this.provider = provider;
        Descriptor = new(
            "shell",
            "1",
            "process",
            "mxc",
            Arguments.ToolParameters(),
            ProcessObservation.Schema,
            "command",
            "environment",
            "none",
            maximum,
            approval
        );
        Resource = new(
            "tool",
            "shell",
            1,
            MxcRuntime.Digest(approval),
            $"Run {MxcRuntime.Shell} on {MxcRuntime.Platform} in the selected workspace "
                + "or private home. Use pwd for the working directory and python -m xeris "
                + $"--help. Deadline depends on the selected environment (up to {maximum}s)."
        )
        {
            Capabilities = Descriptor,
        };
    }

    protected override async Task<string> Dispatch(
        JsonElement args,
        string run,
        IToolOperations ledger,
        string call,
        CancellationToken cancellation
    )
    {
        if (args.GetProperty("command").GetString()!.Contains('\0'))
            throw new InvalidDataException("invalid_command");
        EnvironmentAccess access = ledger.SelectedEnvironment(run);
        if (Resource.Revision != MxcRuntime.Digest(Descriptor.RequiresApproval))
            throw new InvalidDataException("tool_runtime_revision_changed");
        cancellation.ThrowIfCancellationRequested();
        object contracts = ledger.AssignedContracts(run);
        ledger.LocalIntent(run, call);
        try
        {
            ProcessObservation observation = await provider.Execute(
                access,
                "shell",
                args,
                contracts,
                cancellation
            );
            ledger.SettleProcess(run, call, access, observation.ExitCode, null);
            return observation.Result(ledger, run, call);
        }
        catch (SandboxFailure failure)
        {
            ledger.SettleProcess(run, call, access, null, failure.Message);
            cancellation.ThrowIfCancellationRequested();
            if (failure.Message == "output_limit")
                throw ValueSchema.Error("shell", "Output exceeded 32768 bytes per stream.");
            throw new InvalidDataException(failure.Message);
        }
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
