using System.Collections.Concurrent;

namespace Orux.Application.RunManagement;

/// <summary>Tracks active runs so they can be signaled for cancellation.</summary>
public sealed class ActiveRunRegistry
{
    private readonly ConcurrentDictionary<(string Run, string Occurrence), Lease> registrations =
        new();
    /// <summary>Tracks a dispatch until the caller disposes its lease.</summary>
    public Lease Register(
        string run,
        CancellationToken host,
        TimeSpan? remaining,
        bool interruptible = true) => new(this, run, "dispatch", host, remaining, interruptible);

    /// <summary>Tracks a visit until the caller disposes its lease.</summary>
    public Lease RegisterOperation(string run, string visit, CancellationToken host) =>
        new(this, run, visit, host, null, true);

    /// <summary>Signals when a cancelled operation releases its lease.</summary>
    public event Action? CancellationSettled;

    /// <summary>Checks for an active operation.</summary>
    public bool HasOperation(string run) =>
        registrations.Any(p => p.Key.Run == run && p.Key.Occurrence != "dispatch");

    /// <summary>Requests cancellation of every active operation in the run.</summary>
    public void Signal(string run)
    {
        foreach (((string Run, string Occurrence) key, Lease? active) in registrations)
        {
            if (key.Run == run)
                active.Cancel();
        }
    }

    /// <summary>Links a tracked operation to host cancellation and its deadline.</summary>
    public sealed class Lease : IDisposable
    {
        private readonly ActiveRunRegistry registry;
        private readonly CancellationTokenSource source;
        private readonly bool interruptible;
        private readonly (string Run, string Occurrence) id;
        /// <summary>Gets the linked cancellation token.</summary>
        public CancellationToken Token => source.Token;
        /// <summary>Registers an operation with the supplied cancellation policy.</summary>
        public Lease(
            ActiveRunRegistry registry,
            string run,
            string occurrence,
            CancellationToken host,
            TimeSpan? remaining,
            bool interruptible)
        {
            source = CancellationTokenSource.CreateLinkedTokenSource(host);
            if (remaining.HasValue)
                source.CancelAfter(
                    remaining.Value > TimeSpan.Zero ? remaining.Value : TimeSpan.Zero);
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
            catch (ObjectDisposedException)
            {
            }
            catch (AggregateException)
            {
                // Cancellation ran every callback. Continue signalling the other leases.
            }
        }

        /// <inheritdoc />
        public void Dispose()
        {
            registry.registrations.TryRemove(id, out _);
            if (id.Occurrence != "dispatch" && source.IsCancellationRequested)
                registry.CancellationSettled?.Invoke();
            source.Dispose();
        }
    }
}
