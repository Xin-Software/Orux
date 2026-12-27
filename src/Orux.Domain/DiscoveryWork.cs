namespace Orux.Domain;

/// <summary>Owns recovery and retry rules for one discovery item.</summary>
public sealed record DiscoveryWork(
    string Id,
    string? Run,
    string State,
    long Failures,
    long Step,
    long Due,
    string? Checkpoint,
    string? Detail,
    bool HasEffects)
{
    /// <summary>Only a failed item without durable effects can restart manually.</summary>
    public DiscoveryWork? Retry(long now) =>
        State == "failed" && !HasEffects
            ? this with { State = "pending", Due = now, Failures = 0 }
            : null;

    /// <summary>Discards pending or stopped work without interrupting execution.</summary>
    public DiscoveryWork? Discard() =>
        State is "pending" or "backlog" or "failed" or "uncertain"
            ? this with { State = "discarded" }
            : null;

    /// <summary>Applies the retry limit and schedules the next step.</summary>
    public DiscoveryWork Complete(
        string outcome,
        string? detail,
        long? wake,
        long retryAt,
        long now)
    {
        if (outcome == "deferred")
            return this with
            {
                State = "pending",
                Checkpoint = detail,
                Detail = detail,
                Step = Step + 1,
                Failures = 0,
                Due = wake ?? throw new InvalidDataException("missing_discovery_wake"),
            };
        if (outcome == "capacity")
            return this with { State = "pending", Step = Step + 1, Detail = detail, Due = retryAt };

        bool failed = outcome == "failed";
        bool retry = failed && Failures < 2 && !HasEffects;
        return this with
        {
            State = retry ? "pending" : outcome,
            Detail = detail,
            Failures = failed ? Failures + 1 : Failures,
            Due = now + ((Failures + 1) * 30),
        };
    }
}
