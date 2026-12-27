namespace Orux.Contracts.Projections;

/// <summary>Projects discovery signals data from discovery signals.</summary>
public sealed class DiscoverySignalsProjection
{
    /// <summary>Gets the item.</summary>
    public string Item { get; init; } = null!;
    /// <summary>Gets the document.</summary>
    public string Document { get; init; } = null!;
    /// <summary>Gets the revision.</summary>
    public long Revision { get; init; }
    /// <summary>Gets the relevance.</summary>
    public string Relevance { get; init; } = null!;
}
