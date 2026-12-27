namespace Orux.Contracts.Projections;

/// <summary>Projects cited history data from learned documents.</summary>
public sealed class CitedHistoryProjection
{
    /// <summary>Gets the event.</summary>
    public string Event { get; init; } = null!;
}

/// <summary>Projects replay learning data from learned documents.</summary>
public sealed class ReplayLearningProjection
{
    /// <summary>Gets the record identifier.</summary>
    public string Id { get; init; } = null!;
    /// <summary>Gets the revision.</summary>
    public long Revision { get; init; }
}
