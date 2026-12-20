using System.Diagnostics;
using Microsoft.Mxc.Sdk.V1;

namespace Orux.Tools;

internal static class MxcExecution
{
    internal static Task<ProcessObservation> Run(
        ContainerRequest request,
        byte[] payload,
        CancellationToken cancellation,
        ShellPreview? preview = null,
        bool drain = false
    ) => Supervise(
        (stop, interrupt) => Execute(
            request,
            payload,
            stop,
            interrupt,
            cancellation,
            preview,
            drain
        ),
        TimeSpan.FromMilliseconds((double)request.TimeoutMs!),
        cancellation,
        TimeSpan.FromSeconds(5)
    );

    // Native spawn, kill, wait and disposal can all block. The executing task retains
    // ownership if confirmation takes longer than the caller can wait.
    internal static async Task<ProcessObservation> Supervise(
        Func<CancellationToken, Action, Task<ProcessObservation>> execute,
        TimeSpan timeout,
        CancellationToken cancellation,
        TimeSpan grace
    )
    {
        if (cancellation.IsCancellationRequested)
            throw new SandboxFailure("cancelled");
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        deadline.CancelAfter(timeout);
        var stopping = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using CancellationTokenRegistration signal = deadline.Token.Register(
            () => stopping.TrySetResult()
        );
        var stop = new CancellationTokenSource();
        Task<ProcessObservation> pending = Task.Run(
            () => execute(stop.Token, () => stopping.TrySetResult())
        );
        if (await Task.WhenAny(pending, stopping.Task) == pending)
        {
            stop.Dispose();
            return await pending;
        }
        Task settlement = Task.WhenAll(pending, stop.CancelAsync());
        _ = settlement.ContinueWith(
            finished =>
            {
                _ = finished.Exception;
                stop.Dispose();
            },
            TaskScheduler.Default
        );
        try
        {
            await settlement.WaitAsync(grace);
        }
        catch (TimeoutException ex)
        {
            throw new InvalidOperationException("process_settlement_uncertain", ex);
        }
        return await pending;
    }

    private const int PipeLimit = 32768;

    internal static async Task<ReadOnlyMemory<byte>> ReadPipe(
        Stream stream,
        Action interrupt,
        ShellPreview? preview,
        bool error,
        bool drain = false
    )
    {
        byte[] bytes = new byte[PipeLimit + 1];
        int count = 0;
        while (count < bytes.Length)
        {
            int read = await stream.ReadAsync(bytes.AsMemory(count));
            if (read == 0)
                return bytes.AsMemory(0, count);
            count += read;
            preview?.Update(bytes.AsMemory(0, count), error);
        }
        if (drain && preview != null)
        {
            // Continue draining so verbose commands can finish with their actual exit status.
            await stream.CopyToAsync(Stream.Null);
            return preview.CapturedPrefix(bytes.AsSpan(0, PipeLimit));
        }
        interrupt();
        await stream.CopyToAsync(Stream.Null);
        return bytes;
    }

    private static async Task<ProcessObservation> Execute(
        ContainerRequest request,
        byte[] payload,
        CancellationToken stop,
        Action interrupt,
        CancellationToken cancellation,
        ShellPreview? preview,
        bool drain
    )
    {
        if (cancellation.IsCancellationRequested)
            throw new SandboxFailure("cancelled");
        if (stop.IsCancellationRequested)
            throw new SandboxFailure("timeout");
        var timer = Stopwatch.StartNew();
        using MxcProcess process = MxcContainer.Spawn(request);
        using CancellationTokenRegistration signal = stop.Register(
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
        Task<ReadOnlyMemory<byte>> stdout =
            ReadPipe(process.StandardOutput!, interrupt, preview, false, drain);
        Task<ReadOnlyMemory<byte>> stderr =
            ReadPipe(process.StandardError!, interrupt, preview, true, drain);
        try
        {
            using Stream stdin = process.StandardInput!;
            await stdin.WriteAsync(payload);
        }
        catch (Exception)
        {
            interrupt();
            await process.WaitAsync();
            await Task.WhenAll(stdout, stderr);
            throw;
        }
        WaitResult result = await process.WaitAsync();
        await Task.WhenAll(stdout, stderr);
        return Observe(
            result.ExitCode,
            await stdout,
            await stderr,
            timer,
            result.TimedOut || stop.IsCancellationRequested,
            cancellation
        );
    }

    internal static ProcessObservation Observe(
        int exitCode,
        ReadOnlyMemory<byte> output,
        ReadOnlyMemory<byte> errors,
        Stopwatch timer,
        bool timedOut,
        CancellationToken cancellation
    )
    {
        if (cancellation.IsCancellationRequested)
            throw new SandboxFailure("cancelled");
        if (output.Length > PipeLimit || errors.Length > PipeLimit)
            throw new SandboxFailure("output_limit");
        if (timedOut)
            throw new SandboxFailure("timeout");
        return ProcessObservation.Decode(
            exitCode,
            output,
            errors,
            timer.ElapsedMilliseconds
        );
    }
}

internal sealed class SandboxFailure(string reason) : Exception(reason);
