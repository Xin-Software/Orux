namespace Orux.Contracts.Projections;

/// <summary>Projects research sources data from approved references.</summary>
public sealed class ResearchSourcesProjection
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

/// <summary>Projects explore data from approved references.</summary>
public sealed class ExploreProjection
{
    /// <summary>Gets the record identifier.</summary>
    public string Id { get; init; } = null!;
    /// <summary>Gets the revision.</summary>
    public long Revision { get; init; }
    /// <summary>Gets the version.</summary>
    public int Version { get; init; }
    /// <summary>Gets the excerpt.</summary>
    public string Excerpt { get; init; } = null!;
    /// <summary>Indicates whether truncated applies.</summary>
    public bool Truncated { get; init; }
}

/// <summary>Projects references data from approved references.</summary>
public sealed class ReferencesProjection
{
    /// <summary>Gets the record identifier.</summary>
    public string Id { get; init; } = null!;
    /// <summary>Gets the revision.</summary>
    public long Revision { get; init; }
}
