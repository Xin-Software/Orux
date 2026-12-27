namespace Orux.Contracts.Projections;

/// <summary>Projects exchange edges data from exchange links.</summary>
public sealed class ExchangeEdgesProjection
{
    /// <summary>Gets the source.</summary>
    public string Source { get; init; } = null!;
    /// <summary>Gets the kind.</summary>
    public string Kind { get; init; } = null!;
    /// <summary>Gets the target.</summary>
    public string Target { get; init; } = null!;
    /// <summary>Gets the origin.</summary>
    public string Origin { get; init; } = null!;
}

/// <summary>Projects pair links data from exchange links.</summary>
public sealed class PairLinksProjection
{
    /// <summary>Gets the kind.</summary>
    public string Kind { get; init; } = null!;
    /// <summary>Gets the origin.</summary>
    public string Origin { get; init; } = null!;
}
