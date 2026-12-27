namespace Orux.Contracts.Projections;

/// <summary>Projects replay link data from relationship reviews.</summary>
public sealed class ReplayLinkProjection
{
    /// <summary>Gets the confidence.</summary>
    public int? Confidence { get; init; }
    /// <summary>Gets the previous.</summary>
    public string Previous { get; init; } = null!;
    /// <summary>Gets the kind.</summary>
    public string Kind { get; init; } = null!;
    /// <summary>Gets the revision.</summary>
    public long Revision { get; init; }
    /// <summary>Gets the basis.</summary>
    public string Basis { get; init; } = null!;
    /// <summary>Gets the evidence.</summary>
    public string Evidence { get; init; } = null!;
}

/// <summary>Projects reviews data from relationship reviews.</summary>
public sealed class ReviewsProjection
{
    /// <summary>Gets the basis.</summary>
    public string? Basis { get; init; }
    /// <summary>Gets the confidence.</summary>
    public int? Confidence { get; init; }
    /// <summary>Gets the evidence.</summary>
    public string? Evidence { get; init; }
    /// <summary>Gets the revision.</summary>
    public long Revision { get; init; }
    /// <summary>Gets the previous.</summary>
    public string Previous { get; init; } = null!;
    /// <summary>Gets the kind.</summary>
    public string Kind { get; init; } = null!;
}
