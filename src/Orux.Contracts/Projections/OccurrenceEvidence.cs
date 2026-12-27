namespace Orux.Contracts.Projections;

/// <summary>Projects evidence value data from occurrence evidence.</summary>
public sealed class EvidenceValueProjection
{
    /// <summary>Gets the value.</summary>
    public string? Value { get; init; }
    /// <summary>Gets the availability.</summary>
    public string Availability { get; init; } = null!;
    /// <summary>Gets the result case.</summary>
    public string ResultCase { get; init; } = null!;
}
