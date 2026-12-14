using System.Text.Json;
using Orux.Core;
using Orux.Tools;
using Xunit;

namespace Orux.Tests;

/// <summary>Checks native command execution with MXC.</summary>
public sealed class NativeShellTests
{
    /// <summary>Checks shell isolation and the Python environment.</summary>
    [Fact]
    public async Task NativeShellAndIsolatedPython()
    {
        if (!OperatingSystem.IsWindows() && !MxcRuntime.Supported)
        {
            Assert.NotEqual("1", Environment.GetEnvironmentVariable("ORUX_NATIVE_SHELL_TEST"));
            return;
        }
        string backends = string.Join(
            ", ",
            Microsoft
                .Mxc.Sdk.V1.MxcPlatform.GetAvailableBackends()
                .Select(b => b.Backend.ToString())
        );
        if (OperatingSystem.IsWindows() && !backends.Split(", ").Contains("ProcessContainer"))
        {
            Assert.False(MxcRuntime.Supported);
            Assert.NotEqual("1", Environment.GetEnvironmentVariable("ORUX_NATIVE_SHELL_TEST"));
            Console.WriteLine(
                "NO PROCESSCONTAINER. Native containment unqualified. Backend discovery "
                    + $"[{backends}]."
            );
            return;
        }
        Assert.True(
            MxcRuntime.Supported,
            "Native MXC backend failed the isolated interpreter probe. Available backends "
                + $"[{backends}]"
        );
        DirectoryInfo root = Directory.CreateTempSubdirectory();
        try
        {
            DirectoryInfo home = root.CreateSubdirectory("home");
            DirectoryInfo project = root.CreateSubdirectory("project");
            string marker = Path.Combine(root.FullName, "private.txt");
            File.WriteAllText(marker, "private");
            File.WriteAllText(Path.Combine(project.FullName, "data.txt"), "sample");
            Mount mount = StoragePaths.Inspect(project.FullName);
            var env = new Sandbox("dev", StoragePaths.Inspect(home.FullName), "code", "write", "1");
            var registry = new EnvironmentRegistry(
                new() { ["code"] = mount },
                new() { ["dev"] = env }
            );
            var provider = new MxcProvider(registry);
            var access = new EnvironmentAccess("s", "dev", "1", "code", true, false);
            Task<ProcessObservation> Run(
                string command,
                CancellationToken token = default
            ) =>
                provider.Execute(
                    access,
                    "shell",
                    JsonSerializer.SerializeToElement(new { command }),
                    Array.Empty<object>(),
                    token
                );
            bool win = OperatingSystem.IsWindows();
            ProcessObservation result = await Run(win ? "Write-Output native" : "echo native");
            Assert.Equal("native", result.Stdout.Trim());
            ProcessObservation python = await Run(
                "python -c \"import xeris,pathlib; print(xeris.runtime()['shell']); "
                    + "pathlib.Path('flag').write_text('yes'); "
                    + "pathlib.Path.home().joinpath('keep').touch()\" "
            );
            Assert.Equal(MxcRuntime.Shell, python.Stdout.Trim());
            Assert.True(File.Exists(Path.Combine(home.FullName, "keep")));
            Assert.True(File.Exists(Path.Combine(project.FullName, "flag")));
            Assert.Equal(
                "False",
                (
                    await Run(
                        "python -c \"from pathlib import Path; "
                            + "print(Path('../private.txt').exists())\" "
                    )
                ).Stdout.Trim()
            );
            using (
                var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0)
            )
            {
                listener.Start();
                int port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
                ProcessObservation network = await Run(
                    "python -c \"import socket; "
                        + $"socket.create_connection(('127.0.0.1',{port}),1)\" "
                );
                Assert.False(listener.Pending());
                Assert.NotEqual(0, network.ExitCode);
            }
            File.WriteAllText(Path.Combine(project.FullName, "json.py"), "raise Exception()");
            ProcessObservation read = await provider.Execute(
                access with
                {
                    Write = false,
                },
                "workspace_read",
                JsonSerializer.SerializeToElement(
                    new
                    {
                        path = "data.txt",
                        start = 1,
                        count = 1,
                    }
                ),
                Array.Empty<object>(),
                default
            );
            Assert.Contains("sample", read.Stdout);
            access = access with { Write = false };
            ProcessObservation denied = await Run(
                """python -c "from pathlib import Path; Path('denied').touch()" """
            );
            Assert.False(File.Exists(Path.Combine(project.FullName, "denied")));
            Assert.NotEmpty(denied.Stderr);
            access = access with { Write = true };
            if (!win)
            {
                File.CreateSymbolicLink(Path.Combine(project.FullName, "alias"), marker);
                Assert.NotEqual(0, (await Run("cat alias")).ExitCode);
                Directory.CreateSymbolicLink(
                    Path.Combine(project.FullName, "redirect"),
                    root.FullName
                );
                access = access with { Subdirectory = "redirect" };
                await Assert.ThrowsAsync<SandboxFailure>(() => Run("cat private.txt"));
                access = access with { Subdirectory = null };
                registry.Environments["dev"] = env with { TimeoutSeconds = 1 };
                SandboxFailure timeout = await Assert.ThrowsAsync<SandboxFailure>(
                    () =>
                    Run("(sleep 3; touch late) & wait")
                );
                Assert.Equal("timeout", timeout.Message);
                registry.Environments["dev"] = env;
            }
            using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            await Assert.ThrowsAsync<SandboxFailure>(
                () =>
                Run(
                    """python -c "import time; time.sleep(4); open('late','w').close()" """,
                    stop.Token
                )
            );
            await Task.Delay(3000);
            Assert.False(File.Exists(Path.Combine(project.FullName, "late")));
        }
        finally
        {
            root.Delete(true);
        }
    }
}
