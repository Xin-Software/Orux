using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Orux.Core;

namespace Orux.Tools;

internal sealed record ProcessObservation(
    int ExitCode,
    string Stdout,
    string Stderr,
    long DurationMs
)
{
    internal static JsonElement Schema =>
        JsonSerializer.SerializeToElement(
            new
            {
                type = "object",
                required = new[]
                {
                    "exitCode",
                    "stdout",
                    "stderr",
                    "durationMs",
                    "truncated",
                    "artifact",
                },
                additionalProperties = false,
                properties = new
                {
                    exitCode = new { type = "integer" },
                    stdout = new { type = "string" },
                    stderr = new { type = "string" },
                    durationMs = new { type = "integer" },
                    truncated = new { type = "boolean" },
                    artifact = new { type = new[] { "string", "null" } },
                },
            }
        );

    internal string Result(IToolOperations ledger, string run, string call)
    {
        bool truncated = Stdout.Length + Stderr.Length > 1024;
        string Preview(string text) => truncated ? text[..Math.Min(512, text.Length)] : text;
        string? artifact = truncated
            ? ledger.StoreToolArtifact(run, call, Stdout + "\n[stderr]\n" + Stderr)
            : null;
        return JsonSerializer.Serialize(
            new
            {
                ExitCode,
                stdout = Preview(Stdout),
                stderr = Preview(Stderr),
                DurationMs,
                truncated,
                artifact,
            },
            JsonSerializerOptions.Web
        );
    }
}

// Offline programs can only modify their disposable sandbox. Process exit alone
// cannot confirm external effects for a command with network access.
internal sealed class SandboxCall(
    IToolOperations ledger,
    string run,
    string call,
    string? workspace
)
{
    internal void Dispatch() => ledger.LocalIntent(run, call);

    internal void Confirm(int? exitCode, string? error) =>
        ledger.SettleProcess(
            run,
            call,
            new EnvironmentAccess("", "", "", workspace, false, false),
            exitCode,
            error
        );
}

internal static class SandboxProcess
{
    private const string CompletionMarker = "ORUX_EXIT=";

    internal static async Task<ProcessObservation> RunProcess(
        string? dir,
        CommandDefinition command,
        string input,
        CancellationToken ct,
        SandboxCall receipt,
        int timeout = 8,
        string? script = null,
        int outputLimit = 8192,
        bool packaged = false,
        SandboxLimits? limits = null,
        string workingDirectory = ".",
        Action<string>? preview = null
    )
    {
        limits ??= new();
        var info = new ProcessStartInfo("/usr/bin/prlimit")
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        info.Environment.Clear();
        await using NetworkGrant? grant =
            command.Network == "whitelist" ? new NetworkGrant(command.Targets!) : null;
        ConfigureSandbox(info, limits, grant, command.Network);
        ConfigureCommand(info, dir, script, packaged, workingDirectory, limits, command);
        ct.ThrowIfCancellationRequested();
        receipt.Dispatch();
        Stopwatch elapsed = Stopwatch.StartNew();
        using Process process =
            Process.Start(info) ?? throw new InvalidOperationException("sandbox_unavailable");
        using CancellationTokenSource deadline = CancellationTokenSource.CreateLinkedTokenSource(
            ct
        );
        deadline.CancelAfter(TimeSpan.FromSeconds(timeout));
        void Kill()
        {
            try
            {
                if (!process.HasExited)
                    process.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception)
            {
                // The bounded exit check below still requires confirmation.
            }
        }
        using CancellationTokenRegistration registration = deadline.Token.Register(Kill);
        Task<byte[]> Read(Stream stream, string name) =>
            ReadOutput(stream, name, deadline.Token, outputLimit, Kill, preview);

        int? confirmedCode = null;
        Task<byte[]> stdout = Read(process.StandardOutput.BaseStream, "stdout");
        Task<byte[]> stderr = Read(process.StandardError.BaseStream, "stderr");
        try
        {
            await process.StandardInput.WriteAsync(input.AsMemory(), deadline.Token);
            process.StandardInput.Close();
            await Task.WhenAll(stdout, stderr, process.WaitForExitAsync(deadline.Token));
            var encoding = new UTF8Encoding(false, true);
            string errors = encoding.GetString(await stderr);
            int code = process.ExitCode;
            if (packaged)
                code = ReadExitCode(code, ref errors);
            confirmedCode = code;
            return new(code, encoding.GetString(await stdout), errors, elapsed.ElapsedMilliseconds);
        }
        catch (OperationCanceledException)
            when (!ct.IsCancellationRequested && deadline.IsCancellationRequested)
        {
            throw new TimeoutException("command_timeout");
        }
        finally
        {
            Kill();
            await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));
            if (command.Network == "none")
                receipt.Confirm(confirmedCode, confirmedCode == null ? "process_failed" : null);
        }
    }

    private static int ReadExitCode(int code, ref string errors)
    {
        const string trailerPrefix = "\n" + CompletionMarker;
        int marker = errors.LastIndexOf(trailerPrefix, StringComparison.Ordinal);
        if (
            code != 0
            || marker < 0
            || !int.TryParse(errors[(marker + trailerPrefix.Length)..].TrimEnd(), out code)
        )
            throw new InvalidOperationException("sandbox_command_failed");
        errors = errors[..marker];
        return code;
    }

    private static async Task<byte[]> ReadOutput(
        Stream stream,
        string name,
        CancellationToken token,
        int outputLimit,
        Action kill,
        Action<string>? preview
    )
    {
        using var output = new MemoryStream();
        byte[] buffer = new byte[2048];
        long nextPreview = 0;
        int n;
        while ((n = await stream.ReadAsync(buffer, token)) != 0)
        {
            if (output.Length + n > outputLimit)
            {
                kill();
                Capacity.Check("command " + name, checked((int)output.Length + n), outputLimit);
            }
            output.Write(buffer, 0, n);
            if (preview != null && output.Length <= 2048 && Environment.TickCount64 >= nextPreview)
            {
                byte[] data = output.GetBuffer();
                int end = Array.LastIndexOf(
                    data,
                    (byte)10,
                    (int)output.Length - 1,
                    (int)output.Length
                );
                if (end >= 0)
                {
                    string text = Encoding.UTF8.GetString(data, 0, end + 1);
                    if (!text.Contains(CompletionMarker, StringComparison.Ordinal))
                        preview(name + "\n" + text);
                    nextPreview = Environment.TickCount64 + 100;
                }
            }
        }
        return output.ToArray();
    }

    private static void ConfigureSandbox(
        ProcessStartInfo info,
        SandboxLimits limits,
        NetworkGrant? grant,
        string network
    )
    {
        foreach (
            string arg in new[]
            {
                $"--as={(long)limits.MemoryMiB * 1048576}",
                $"--cpu={limits.CpuSeconds}",
                "--fsize=1048576",
                "--nofile=128",
                "--",
                "/usr/bin/bwrap",
                "--unshare-all",
                "--unshare-user",
                "--disable-userns",
                "--die-with-parent",
                "--new-session",
                "--clearenv",
                "--ro-bind",
                "/usr",
                "/usr",
                "--symlink",
                "usr/bin",
                "/bin",
                "--symlink",
                "usr/lib",
                "/lib",
            }
        )
            info.ArgumentList.Add(arg);
        ConfigureNetwork(info, grant, network);
        if (Directory.Exists("/usr/lib64"))
            foreach (string arg in new[] { "--symlink", "usr/lib64", "/lib64" })
                info.ArgumentList.Add(arg);
        foreach (
            string arg in new[]
            {
                "--proc",
                "/proc",
                "--dev",
                "/dev",
                "--size",
                ((long)limits.TemporaryMiB * 1048576).ToString(
                    System.Globalization.CultureInfo.InvariantCulture
                ),
                "--tmpfs",
                "/tmp",
                "--dir",
                "/tool",
            }
        )
            info.ArgumentList.Add(arg);
    }

    private static void ConfigureNetwork(ProcessStartInfo info, NetworkGrant? grant, string network)
    {
        if (grant != null)
            foreach (string arg in new[] { "--ro-bind", grant.DirectoryPath, "/run/orux-egress" })
                info.ArgumentList.Add(arg);
        if (network == "yes")
        {
            info.ArgumentList.Add("--share-net");
            foreach (string file in new[] { "/etc/resolv.conf", "/etc/hosts" })
                if (File.Exists(file))
                    foreach (string arg in new[] { "--ro-bind", file, file })
                        info.ArgumentList.Add(arg);
        }
    }

    private static void ConfigureCommand(
        ProcessStartInfo info,
        string? dir,
        string? script,
        bool packaged,
        string workingDirectory,
        SandboxLimits limits,
        CommandDefinition command
    )
    {
        ConfigureMounts(info, dir, script, packaged);
        foreach (
            string arg in new[]
            {
                "--chdir",
                dir == null ? "/tool" : "/work/" + workingDirectory,
                "--setenv",
                "PATH",
                "/usr/bin",
                "--",
                "/usr/bin/prlimit",
                $"--nproc={limits.Processes}",
                "--",
            }
        )
            info.ArgumentList.Add(arg);
        // A completion trailer distinguishes sandbox setup failure from the program's exit status.
        if (packaged)
            foreach (
                string arg in new[]
                {
                    "/bin/sh",
                    "-c",
                    $"\"$@\"; code=$?; printf '\\n{CompletionMarker}%d\\n' \"$code\" >&2",
                    "orux-tool",
                }
            )
                info.ArgumentList.Add(arg);
        info.ArgumentList.Add(command.Executable);
        foreach (string arg in command.Arguments)
            info.ArgumentList.Add(arg);
    }

    private static void ConfigureMounts(
        ProcessStartInfo info,
        string? dir,
        string? script,
        bool packaged
    )
    {
        if (dir != null)
            foreach (string arg in new[] { "--ro-bind", dir, "/work" })
                info.ArgumentList.Add(arg);
        if (script != null)
            foreach (
                string arg in new[] { "--ro-bind", script, "/tool/" + Path.GetFileName(script) }
            )
                info.ArgumentList.Add(arg);
        if (packaged)
            foreach (string arg in new[] { "--cap-drop", "ALL", "--remount-ro", "/" })
                info.ArgumentList.Add(arg);
    }
}
