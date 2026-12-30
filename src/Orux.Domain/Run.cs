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

/// <summary>Owns a run's identity and lifecycle.</summary>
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
    public bool Expire()
    {
        if (State != "queued")
            return Cancel() != null;
        Fail();
        return true;
    }

    /// <summary>Gets the redacted result to persist with the transition.</summary>
    public string? Result { get; private set; }

    /// <summary>Applies a scheduler observation through the lifecycle rules.</summary>
    public void Observe(string state, string? result = null)
    {
        switch (state)
        {
            case "running":
                Start();
                break;
            case "suspended":
                Suspend();
                break;
            case "resuming":
                Resume();
                break;
            case "completed":
                Complete(result);
                break;
            case "failed":
                Fail();
                break;
            case "interrupted":
                Interrupt();
                break;
            case "uncertain":
                MarkUncertain();
                break;
            case "cancelled":
                FinishCancellation();
                break;
            case "cancelling":
                Cancel();
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(state));
        }
    }

    /// <summary>Starts a claimed run or continues suspended work.</summary>
    public void Start() => Move("running", State is "queued" or "resuming" or "suspended");

    /// <summary>Waits for workflow input or an external operation.</summary>
    public void Suspend() => Move("suspended", State is "running" or "resuming");

    /// <summary>Makes work eligible for another dispatch.</summary>
    public void Resume() => Move("resuming", State is "running" or "suspended");

    /// <summary>Accepts the validated output of a run or its reconciliation.</summary>
    public void Complete(string? result) => Move("completed", CanSettle, result);

    /// <summary>Records a failure or expires work that never started.</summary>
    public void Fail() => Move("failed", CanSettle || State == "queued");

    /// <summary>Records a crash with no ambiguous effects.</summary>
    public void Interrupt() => Move("interrupted", IsActive(State) && State != "queued");

    /// <summary>Propagates uncertain effects even after a parent failed or was cancelled.</summary>
    public void MarkUncertain() => Move("uncertain", State != "completed" && State != "queued");

    /// <summary>Settles cancellation after the worker or operator confirms the outcome.</summary>
    public void FinishCancellation() => Move("cancelled", CanSettle || State == "queued");

    private bool CanSettle => State is "running" or "resuming" or "suspended"
        or "cancelling" or "interrupted" or "uncertain";

    private void Move(string next, bool allowed, string? result = null)
    {
        if (State == next)
            return;
        if (!allowed)
            throw new InvalidOperationException($"Cannot change a run from {State} to {next}.");
        State = next;
        Result = result;
    }

    /// <summary>Cancels queued work immediately and requests active work to stop.</summary>
    public RunCancellation? Cancel()
    {
        string next = CancellationState(State);
        if (next == State)
            return null;
        Move(next, true);
        return new(Id, State);
    }
}
