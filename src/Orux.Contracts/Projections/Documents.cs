namespace Orux.Contracts.Projections;

/// <summary>Projects next embedding data from documents.</summary>
public sealed class NextEmbeddingProjection
{
    /// <summary>Gets the record identifier.</summary>
    public string Id { get; init; } = null!;
    /// <summary>Gets the revision.</summary>
    public long Revision { get; init; }
    /// <summary>Gets the hash.</summary>
    public string Hash { get; init; } = null!;
    /// <summary>Gets the input.</summary>
    public string Input { get; init; } = null!;
}

/// <summary>Projects pending discoveries data from documents.</summary>
public sealed class PendingDiscoveriesProjection
{
    /// <summary>Gets the record identifier.</summary>
    public string Id { get; init; } = null!;
    /// <summary>Gets the revision.</summary>
    public long Revision { get; init; }
    /// <summary>Gets the content.</summary>
    public object Content { get; init; } = null!;
}
