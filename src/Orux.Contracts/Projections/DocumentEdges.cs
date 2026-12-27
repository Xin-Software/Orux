namespace Orux.Contracts.Projections;

/// <summary>Projects scope links data from document edges.</summary>
public sealed class ScopeLinksProjection
{
    /// <summary>Gets the kind.</summary>
    public string Kind { get; init; } = null!;
    /// <summary>Gets the dst.</summary>
    public string Dst { get; init; } = null!;
}
