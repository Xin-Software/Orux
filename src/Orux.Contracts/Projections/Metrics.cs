namespace Orux.Contracts.Projections;

/// <summary>Projects metrics data from metrics.</summary>
public sealed class MetricsProjection
{
    /// <summary>Gets the name.</summary>
    public string Name { get; init; } = null!;
    /// <summary>Gets the value.</summary>
    public double Value { get; init; }
    /// <summary>Gets the sequence number.</summary>
    public long Seq { get; init; }
}
