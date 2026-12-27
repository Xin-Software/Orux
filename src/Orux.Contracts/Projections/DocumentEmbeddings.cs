namespace Orux.Contracts.Projections;

/// <summary>Projects vectors data from document embeddings.</summary>
public sealed class VectorsProjection
{
    /// <summary>Gets the vector.</summary>
    public string? Vector { get; init; }
    /// <summary>Gets the rowid.</summary>
    public long Rowid { get; init; }
    /// <summary>Gets the record identifier.</summary>
    public string Id { get; init; } = null!;
    /// <summary>Gets the revision.</summary>
    public long Revision { get; init; }
}
