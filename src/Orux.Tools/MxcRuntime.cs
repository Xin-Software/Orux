using System.Security.Cryptography;
using Microsoft.Mxc.Sdk.V1;
using Orux.Core;

namespace Orux.Tools;

internal sealed record LaunchPaths(
    Mount? Home,
    Mount? Project,
    string? Workspace,
    Dictionary<string, string> Shared,
    string Mode,
    int Seconds,
    Mount[] Programs,
    string Network
)
{
    internal string WorkingDirectory => Workspace ?? Home!.Path;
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
                .Append(Path.Combine(Library, "cli", "orux"))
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
            ContainerRequest request = Request(null);
            if (Windows && MxcContainer.Probe(request).Tier == null)
                return false;
            return MxcExecution.Run(request, [], default).GetAwaiter().GetResult().ExitCode == 0;
        }
        catch (Exception)
        {
            return false;
        }
    }
    );
    internal static bool Supported => Available.Value;

    private static void Grant(FilesystemPolicy fs, LaunchPaths paths)
    {
        bool write = paths.Mode == "write";
        foreach (Mount mount in paths.Programs)
            fs.ReadonlyPaths.Add(mount.Path);
        if (paths.Workspace != null)
            (write ? fs.ReadwritePaths : fs.ReadonlyPaths).Add(paths.Workspace);
        if (paths.Home != null)
            fs.ReadwritePaths.Add(paths.Home.Path);
        foreach ((string path, string mode) in paths.Shared)
            (write && mode == "write" ? fs.ReadwritePaths : fs.ReadonlyPaths).Add(path);
    }

    private static void ProtectHost(FilesystemPolicy fs, bool outbound)
    {
        // MXC must own the resolver and its symlink chain to forward loopback DNS.
        // Mask individual files for online tools. Offline tools need no host configuration.
        string[] denied = outbound
            ? [
                "/etc/passwd", "/etc/group", "/etc/shadow", "/etc/gshadow",
                "/etc/passwd-", "/etc/group-", "/etc/shadow-", "/etc/gshadow-",
                "/etc/default", "/etc/sysconfig", "/etc/krb5.keytab", "/etc/letsencrypt",
                "/etc/environment", "/etc/ssh", "/etc/sudoers", "/etc/sudoers.d",
                "/etc/ssl/private", "/etc/pki/tls/private", "/etc/wireguard",
                "/etc/NetworkManager/system-connections",
                "/etc/credstore", "/etc/credstore.encrypted", "/etc/orux",
            ]
            : ["/etc", "/run", "/var", "/usr/local"];
        foreach (string path in denied.Where(Path.Exists))
            fs.DeniedPaths.Add(path);
    }

    internal static ContainerRequest Request(LaunchPaths? paths, bool brain = false)
    {
        string script = paths == null ? Path.Combine(Library, "probe.py") : Script;
        if (brain)
            script = Path.Combine(Library, "brain_host.py");
        var fs = new FilesystemPolicy();
        fs.ReadonlyPaths.Add(Library);
        if (paths != null)
            Grant(fs, paths);
        Dictionary<string, string> environment = [];
        NetworkPolicy network = new();
        if (paths?.Network == "outbound")
        {
            if (!OperatingSystem.IsLinux())
                throw new SandboxFailure("network_unsupported");
            network = new NetworkPolicy
            {
                Egress = new NetworkEgressPolicy { Default = NetworkAction.Allow },
            };
        }
        if (Windows)
        {
            fs.ReadonlyPaths.Add(Path.GetDirectoryName(Python)!);
            environment["SystemRoot"] = Environment.GetFolderPath(
                Environment.SpecialFolder.Windows
            );
        }
        else
            ProtectHost(fs, paths?.Network == "outbound");
        return new($"\"{Python}\" -ISB \"{script}\"")
        {
            Containment = Windows
                ? new Containment.ProcessContainer()
                : new Containment.Bubblewrap(),
            WorkingDirectory = paths?.WorkingDirectory ?? Library,
            TimeoutMs = checked((uint)(paths?.Seconds ?? 30) * 1000),
            Filesystem = fs,
            Network = network,
            Environment = environment,
            InheritDefaultEnvironment = false,
        };
    }

}
