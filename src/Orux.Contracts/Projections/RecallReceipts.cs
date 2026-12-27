namespace Orux.Contracts.Projections;

/// <summary>Projects direct usage data from recall receipts.</summary>
public sealed class DirectUsageProjection
{
    /// <summary>Gets the record identifier.</summary>
    public long Id { get; init; }
    /// <summary>Gets the visit.</summary>
    public string Visit { get; init; } = null!;
    /// <summary>Gets the sources.</summary>
    public string Sources { get; init; } = null!;
    /// <summary>Gets the requests.</summary>
    public string Requests { get; init; } = null!;
    /// <summary>Gets the ambiguous requests.</summary>
    public string AmbiguousRequests { get; init; } = null!;
}
