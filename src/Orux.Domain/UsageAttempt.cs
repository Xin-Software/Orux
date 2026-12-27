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
