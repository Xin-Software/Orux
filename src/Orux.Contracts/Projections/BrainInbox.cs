namespace Orux.Contracts.Projections;

/// <summary>Projects integration stimulus data from brain inbox.</summary>
public sealed class IntegrationStimulusProjection
{
    /// <summary>Gets the message.</summary>
    public string Message { get; init; } = null!;
    /// <summary>Gets the reply.</summary>
    public string Reply { get; init; } = null!;
}

/// <summary>Projects recent work data from brain inbox.</summary>
public sealed class RecentWorkProjection
{
    /// <summary>Gets the event.</summary>
    public string Event { get; init; } = null!;
    /// <summary>Gets the message.</summary>
    public string Message { get; init; } = null!;
}

/// <summary>Projects discovery progress data from brain inbox.</summary>
public sealed class DiscoveryProgressProjection
{
    /// <summary>Gets the record identifier.</summary>
    public string Id { get; init; } = null!;
    /// <summary>Gets the revision.</summary>
    public long Revision { get; init; }
}

/// <summary>Projects brain status data from brain inbox.</summary>
public sealed class BrainStatusProjection
{
    /// <summary>Gets the thread.</summary>
    public string Thread { get; init; } = null!;
    /// <summary>Gets the message.</summary>
    public string Message { get; init; } = null!;
}
