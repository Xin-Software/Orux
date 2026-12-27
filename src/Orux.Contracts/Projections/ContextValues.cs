namespace Orux.Contracts.Projections;

/// <summary>Projects collect changes data from context values.</summary>
public sealed class CollectChangesProjection
{
    /// <summary>Gets the new schema.</summary>
    public string? NewSchema { get; init; }
    /// <summary>Gets the name.</summary>
    public string Name { get; init; } = null!;
    /// <summary>Gets the current.</summary>
    public long Current { get; init; }
    /// <summary>Indicates whether matches applies.</summary>
    public bool Matches { get; init; }
}
