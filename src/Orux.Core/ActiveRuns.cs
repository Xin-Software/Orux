using System.Collections.Concurrent;

namespace Orux.Core;

/// <summary>Tracks active runs so they can be signaled for cancellation.</summary>
public sealed class ActiveRunRegistry
{
    private readonly ConcurrentDictionary<(string Run, string Occurrence), Lease> registrations =
        new();
    internal Lease Register(
        string run,
        CancellationToken host,
        TimeSpan? remaining,
        bool interruptible = true
    ) => new(this, run, "dispatch", host, remaining, interruptible);

    internal Lease RegisterOperation(string run, string visit, CancellationToken host) =>
        new(this, run, visit, host, null, true);

    internal event Action? CancellationSettled;

    internal bool HasOperation(string run) =>
        registrations.Any(p => p.Key.Run == run && p.Key.Occurrence != "dispatch");

    internal void Signal(string run)
    {
        foreach (((string Run, string Occurrence) key, Lease? active) in registrations)
        {
            if (key.Run == run)
                active.Cancel();
        }
    }

    internal sealed class Lease : IDisposable
    {
        private readonly ActiveRunRegistry registry;
        private readonly CancellationTokenSource source;
        private readonly bool interruptible;
        private readonly (string Run, string Occurrence) id;
        public CancellationToken Token => source.Token;
        public Lease(
            ActiveRunRegistry registry,
            string run,
            string occurrence,
            CancellationToken host,
            TimeSpan? remaining,
            bool interruptible
        )
        {
            source = CancellationTokenSource.CreateLinkedTokenSource(host);
            if (remaining.HasValue)
                source.CancelAfter(
                    remaining.Value > TimeSpan.Zero ? remaining.Value : TimeSpan.Zero
                );
            this.registry = registry;
            this.interruptible = interruptible;
            id = (run, occurrence);
            if (!registry.registrations.TryAdd(id, this))
                throw new InvalidOperationException("Duplicate active run");
        }

        internal void Cancel()
        {
            if (!interruptible)
                return;
            try
            {
                source.Cancel();
            }
            catch (ObjectDisposedException) { }
            catch (AggregateException)
            {
                // Cancellation ran every callback. Continue signalling the other leases.
            }
        }

        public void Dispose()
        {
            registry.registrations.TryRemove(id, out _);
            if (id.Occurrence != "dispatch" && source.IsCancellationRequested)
                registry.CancellationSettled?.Invoke();
            source.Dispose();
        }
    }
}
