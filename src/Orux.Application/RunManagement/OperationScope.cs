using System.Collections.Concurrent;

namespace Orux.Application.RunManagement;

// In-process execution capability installed only by the native operation adapter.
// It admits governed work while a workflow is durably suspended; it grants no resources.
/// <summary>Provides operation scope operations.</summary>
public sealed class OperationScope : IDisposable
{
    private static readonly AsyncLocal<OperationScope?> current = new();
    private static readonly ConcurrentDictionary<(string Run, string Visit), OperationScope>
        active = new();
    private readonly OperationScope? prior;
    private readonly string run;
    private readonly string visit;
    private readonly CancellationToken token;
    private bool disposed;

    /// <summary>Creates a scope for an operation.</summary>
    public OperationScope(string run, string visit, CancellationToken token)
    {
        this.run = run;
        this.visit = visit;
        this.token = token;
        if (!active.TryAdd((run, visit), this))
            throw new InvalidOperationException("Duplicate operation occurrence.");
        prior = current.Value;
        current.Value = this;
    }

    /// <summary>Checks whether the operation scope allows.</summary>
    public static bool Allows(string run) =>
        current.Value is { disposed: false } scope
        && scope.run == run
        && !scope.token.IsCancellationRequested;

    /// <summary>Checks whether the operation scope can admit.</summary>
    public static bool CanAdmit(string run, string? state) =>
        current.Value is { disposed: false } scope
            ? scope.run == run
                && !scope.token.IsCancellationRequested
                && state is "running" or "resuming" or "suspended"
            : state == "running";

    /// <summary>Checks for another active run.</summary>
    public static bool OtherActive(string run, string? visit) =>
        visit != null
        && current.Value?.visit != visit
        && active.TryGetValue((run, visit), out OperationScope? scope)
        && !scope.disposed;

    /// <inheritdoc />
    public void Dispose()
    {
        disposed = true;
        active.TryRemove((run, visit), out _);
        current.Value = prior;
    }
}
