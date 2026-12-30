namespace Orux.Domain;

/// <summary>Identifies a provider reservation and its current settlement state.</summary>
public sealed record UsageAttempt(string Run, string Id, string State)
{
    /// <summary>Only an open reservation accepts a new settlement.</summary>
    public bool Reserved => State == "reserved";

    /// <summary>Returns the previous outcome only for an identical report.</summary>
    public bool Replay(bool identical)
    {
        if (Reserved || !identical)
            throw new InvalidOperationException("settlement_conflict");
        return State == "settled";
    }

    /// <summary>Checks cumulative reservations and returns the remaining output ceiling.</summary>
    public static int? OutputCeiling(
        int? inputLimit,
        int? outputLimit,
        long chargedInput,
        long chargedOutput,
        int input,
        int? requested,
        bool allowReduction)
    {
        if (chargedInput + input > inputLimit)
            throw new InvalidOperationException("input_budget_limit");
        if (outputLimit is not { } budget)
            return null;
        long remaining = budget - chargedOutput;
        if (remaining <= 0 || (!allowReduction && requested > remaining))
            throw new InvalidOperationException("output_budget_limit");
        return (int)remaining;
    }
}

/// <summary>Captures the reported token counts including cache details.</summary>
public sealed record UsageReport(
    long? Input,
    long? Output,
    long? Cached,
    long? Reasoning,
    long? CacheTotal,
    long? Brief,
    long? Extended);
