namespace Orux.Contracts.Projections;

/// <summary>Projects citation data from reference reads.</summary>
public sealed class CitationProjection
{
    /// <summary>Gets the record identifier.</summary>
    public string Id { get; init; } = null!;
    /// <summary>Gets the revision.</summary>
    public long Revision { get; init; }
    /// <summary>Gets the version.</summary>
    public int Version { get; init; }
    /// <summary>Gets the retrieved.</summary>
    public string Retrieved { get; init; } = null!;
}
