using System.Security.Cryptography;
using Microsoft.Mxc.Sdk.V1;
using Orux.Core;

namespace Orux.Tools;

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
            return MxcExecution.Run(request, [], default).GetAwaiter().GetResult().ExitCode == 0;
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
