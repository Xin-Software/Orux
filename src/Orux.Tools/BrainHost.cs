using System.Diagnostics;

namespace Orux.Tools;

internal static class BrainHost
{
    internal static Task<ProcessObservation> Run(
        string account,
        byte[] payload,
        CancellationToken cancellation,
        ShellPreview? preview,
        CommandBridge? channel
    ) => MxcExecution.Supervise(
        (stop, interrupt) => Execute(
            account,
            payload,
            stop,
            interrupt,
            cancellation,
            preview,
            channel
        ),
        TimeSpan.FromSeconds(30),
        cancellation,
        TimeSpan.FromSeconds(5)
    );

    private static ProcessStartInfo Launcher(string account)
    {
        bool shared = account == Environment.UserName;
        var info = new ProcessStartInfo(shared ? MxcRuntime.Python : "/usr/bin/sudo")
        {
            UseShellExecute = false,
            WorkingDirectory = "/",
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        info.Environment.Clear();
        if (!shared)
            foreach (string argument in new[] { "-n", "-u", account, "--", MxcRuntime.Python })
                info.ArgumentList.Add(argument);
        info.ArgumentList.Add("-ISB");
        info.ArgumentList.Add(Path.Combine(MxcRuntime.Library, "brain_host.py"));
        return info;
    }

    private static async Task<ProcessObservation> Execute(
        string account,
        byte[] payload,
        CancellationToken stop,
        Action interrupt,
        CancellationToken cancellation,
        ShellPreview? preview,
        CommandBridge? channel
    )
    {
        var timer = Stopwatch.StartNew();
        stop.ThrowIfCancellationRequested();
        using Process child = Process.Start(Launcher(account))
            ?? throw new SandboxFailure("host_unavailable");
        channel?.Attach(child.Id);
        Task<ReadOnlyMemory<byte>> output = MxcExecution.ReadPipe(
            child.StandardOutput.BaseStream,
            interrupt,
            preview,
            false,
            drain: true
        );
        Task<ReadOnlyMemory<byte>> error = MxcExecution.ReadPipe(
            child.StandardError.BaseStream,
            interrupt,
            preview,
            true,
            drain: true
        );
        // EOF tells the launcher to kill its command group, including across sudo.
        using Stream input = child.StandardInput.BaseStream;
        using CancellationTokenRegistration signal = stop.Register(input.Close);
        await input.WriteAsync(payload, stop);
        await child.WaitForExitAsync();
        return MxcExecution.Observe(
            child.ExitCode,
            await output,
            await error,
            timer,
            stop.IsCancellationRequested,
            cancellation
        );
    }
}
