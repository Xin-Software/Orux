namespace Orux.Domain.Runs;

/// <summary>Identifies a workflow revision and the immutable input accepted for a run.</summary>
public sealed record RunInput(
    string Workflow,
    string Version,
    string Prompt,
    string Key,
    string Fingerprint,
    string? Session,
    string? PolicyRevision);

/// <summary>Owns a run's identity, admission and cancellation decisions.</summary>
public sealed class Run
{
    private Run(string id, string owner, RunInput input, DateTimeOffset created, string state)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(owner);
        ArgumentException.ThrowIfNullOrWhiteSpace(input.Workflow);
        ArgumentException.ThrowIfNullOrWhiteSpace(input.Version);
        Id = id;
        Owner = owner;
        Input = input;
        Created = created;
        State = state;
        OriginalState = state;
    }

    /// <summary>Gets the stable identifier assigned at admission.</summary>
    public string Id { get; }

    /// <summary>Gets the principal that owns the run.</summary>
    public string Owner { get; }

    /// <summary>Gets the pinned input.</summary>
    public RunInput Input { get; }

    /// <summary>Gets the admission time.</summary>
    public DateTimeOffset Created { get; }

    /// <summary>Gets the state before the first change in this transaction.</summary>
    public string OriginalState { get; }

    /// <summary>Gets the current lifecycle state.</summary>
    public string State { get; private set; }

    /// <summary>Creates a queued run after the caller has checked admission policy.</summary>
    public static Run Admit(string owner, RunInput input, DateTimeOffset created) =>
        new(Guid.NewGuid().ToString("N"), owner, input, created, "queued");

    /// <summary>Restores a persisted run without repeating admission or raising events.</summary>
    public static Run Restore(
        string id,
        string owner,
        RunInput input,
        DateTimeOffset created,
        string state)
    {
        if (!IsActive(state) && !IsTerminal(state))
            throw new ArgumentOutOfRangeException(nameof(state));
        return new(id, owner, input, created, state);
    }

    private static bool IsActive(string state) => state switch
    {
        "queued" or "running" or "resuming" => true,
        "suspended" or "cancelling" => true,
        _ => false,
    };

    /// <summary>Checks whether execution has stopped, including runs awaiting review.</summary>
    public static bool IsTerminal(string state) => state switch
    {
        "completed" or "cancelled" or "failed" => true,
        "interrupted" or "uncertain" => true,
        _ => false,
    };

    /// <summary>Determines the cancellation target for a root or a child run.</summary>
    public static string CancellationState(string state) => state switch
    {
        "queued" => "cancelled",
        "running" or "resuming" or "suspended" => "cancelling",
        _ => state,
    };

    /// <summary>Queued work can fail immediately. Active work must settle first.</summary>
    public static string ExpirationState(string state) =>
        state == "queued" ? "failed" : CancellationState(state);

    /// <summary>Cancels queued work immediately and requests active work to stop.</summary>
    public RunCancellation? Cancel()
    {
        string next = CancellationState(State);
        if (next == State)
            return null;
        State = next;
        return new(Id, State);
    }
}
