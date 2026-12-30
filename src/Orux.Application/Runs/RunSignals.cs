namespace Orux.Application.Runs;

internal sealed class RunSignals : IRunWake
{
    private readonly TaskCompletionSource discoveryReady = new(
        TaskCreationOptions.RunContinuationsAsynchronously);

    private readonly Lock wakeLock = new();
    private bool disposed;
    private readonly SemaphoreSlim wake = new(0, 8);

    internal void SignalDiscovery() => discoveryReady.TrySetResult();

    internal Task WaitForDiscovery(CancellationToken token) =>
        discoveryReady.Task.WaitAsync(token);

    /// <summary>Waits until work is available for dispatch.</summary>
    public Task WaitForWork(
        CancellationToken token) => wake.WaitAsync(
            TimeSpan.FromSeconds(1),
            token);

    internal void Stop()
    {
        lock (wakeLock)
        {
            disposed = true;
            wake.Dispose();
        }
    }

    internal void Wake()
    {
        // Cancellation callbacks can race with commit notifications and disposal.
        lock (wakeLock)
            if (!disposed && wake.CurrentCount < 8)
                wake.Release();
    }
}
