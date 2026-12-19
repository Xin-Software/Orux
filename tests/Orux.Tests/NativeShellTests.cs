using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Orux.Core;
using Orux.Tools;
using Xunit;

namespace Orux.Tests;

/// <summary>Checks native command execution with MXC.</summary>
public sealed class NativeShellTests
{
    /// <summary>Old configuration and package files cannot install executable tools.</summary>
    [Fact]
    public void LegacyCommandsCannotActivateTools()
    {
        DirectoryInfo state = Directory.CreateTempSubdirectory();
        try
        {
            string commands = Path.Combine(state.FullName, "commands.json");
            File.WriteAllText(
                commands,
                """[{"name":"count","executable":"/usr/bin/wc","arguments":[],"network":"none"}]"""
            );
            string packages = Directory.CreateDirectory(
                Path.Combine(state.FullName, "registered-tools")
            ).FullName;
            string marker = Path.Combine(packages, "count.active");
            File.WriteAllText(marker, new string('a', 64));
            IConfiguration config = new ConfigurationBuilder()
                .AddInMemoryCollection(
                    new Dictionary<string, string?> { ["ORUX_COMMANDS"] = commands }
                )
                .Build();
            var catalog = new Catalog();
            new LocalToolsModule().Configure(
                new ServiceCollection(),
                catalog,
                state.FullName,
                config
            );
            Assert.Empty(catalog.ToolGrants);
            Assert.True(File.Exists(marker));
        }
        finally
        {
            state.Delete(true);
        }
    }

    /// <summary>Shell previews protect split credentials and retain both output tails.</summary>
    [Fact]
    public void LiveShellOutput()
    {
        var secrets = new ProtectedValues();
        secrets.Register("tokené");
        var previews = new ExecutionPreviews(secrets);
        JsonElement input = JsonSerializer.SerializeToElement(new { command = "example" });
        using (var preview = new ShellPreview(previews, secrets, "run", "call", input))
        {
            byte[] bytes = "text tokené"u8.ToArray();
            preview.Update(bytes.AsMemory(0, bytes.Length - 1), false);
            Assert.DoesNotContain("token", previews.Read("run")!.Text);
            preview.Update(bytes, false);
            Assert.Contains("[redacted]", previews.Read("run")!.Text);
            byte[] output = System.Text.Encoding.UTF8.GetBytes(new string('x', 9000) + "end");
            preview.Update(output, false);
            preview.Update("warning"u8.ToArray(), true);
            string text = previews.Read("run")!.Text;
            Assert.StartsWith("$ example", text);
            Assert.EndsWith("end\n[stderr]\nwarning", text);
            Assert.True(text.Length <= 8192);
        }
        Assert.Null(previews.Read("run"));
    }

    /// <summary>Cancellation before spawn has a definite outcome.</summary>
    [Fact]
    public async Task CancelledBeforeLaunch()
    {
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        SandboxFailure error = await Assert.ThrowsAsync<SandboxFailure>(
            () => MxcExecution.Supervise(
                (_, _) => throw new InvalidOperationException(),
                TimeSpan.FromSeconds(1),
                cancelled.Token,
                TimeSpan.FromSeconds(1)
            )
        );
        Assert.Equal("cancelled", error.Message);
    }

    /// <summary>Caller cancellation stops GitHub authentication before launch.</summary>
    [Fact]
    public async Task CancelledGitHubAuthentication()
    {
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        SandboxFailure error = await Assert.ThrowsAsync<SandboxFailure>(
            () => GitHubAuthentication.Read(cancelled.Token)
        );
        Assert.Equal("cancelled", error.Message);
    }

    /// <summary>A kill request cannot establish exit or stream closure.</summary>
    [Fact]
    public async Task StalledCleanupRemainsUnconfirmed()
    {
        var stalled = new TaskCompletionSource<ProcessObservation>();
        using var cancellation = new CancellationTokenSource();
        var started = new TaskCompletionSource<CancellationToken>();
        Task<ProcessObservation> operation = MxcExecution.Supervise(
            (stop, _) =>
            {
                started.SetResult(stop);
                return stalled.Task;
            },
            TimeSpan.FromMinutes(1),
            cancellation.Token,
            TimeSpan.FromMilliseconds(50)
        );
        CancellationToken termination = await started.Task;
        cancellation.Cancel();
        try
        {
            InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(
                () => operation.WaitAsync(TimeSpan.FromSeconds(5))
            );
            Assert.Equal("process_settlement_uncertain", error.Message);
            Assert.True(termination.IsCancellationRequested);
        }
        finally
        {
            stalled.SetCanceled();
        }
    }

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
                    ShellTool.Command(command),
                    access,
                    Array.Empty<object>(),
                    token
                );
            await CheckExecutable(provider, access, registry);
            bool win = OperatingSystem.IsWindows();
            ProcessObservation result = await Run(win ? "Write-Output native" : "echo native");
            Assert.Equal("native", result.Stdout.Trim());
            ProcessObservation python = await Run(
                "python -c \"import orux,pathlib; print(orux.runtime()['shell']); "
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
                new ProjectOperation(
                    "code",
                    "workspace_read",
                    JsonSerializer.SerializeToElement(
                        new { path = "data.txt", start = 1, count = 1 }
                    )
                ),
                access with { Write = false, Environment = "" },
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

    private static async Task CheckExecutable(
        MxcProvider provider,
        EnvironmentAccess access,
        EnvironmentRegistry registry
    )
    {
        Task<ProcessObservation> Run(Executable executable, EnvironmentAccess grant) =>
            provider.Execute(executable, grant, Array.Empty<object>(), default);
        var write = new Executable(MxcRuntime.Python, "-ISB", "-c", "open('bad','w').close()");
        Assert.NotEqual(0, (await Run(write, access with { Write = false })).ExitCode);
        await Assert.ThrowsAsync<SandboxFailure>(
            () => Run(write, access with { Workspace = null })
        );
        await Assert.ThrowsAsync<SandboxFailure>(
            () => Run(write, access with { Environment = "" })
        );
        await Assert.ThrowsAsync<SandboxFailure>(() => Run(new Executable("python"), access));
        Sandbox original = registry.Environments["dev"];
        registry.Environments["dev"] = original with { Access = "read" };
        await Assert.ThrowsAsync<SandboxFailure>(() => Run(write, access));
        registry.Environments["dev"] = original;
    }
}
