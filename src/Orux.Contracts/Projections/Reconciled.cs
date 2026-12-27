namespace Orux.Contracts.Projections;

/// <summary>Projects merge contexts data from reconciled.</summary>
public sealed class MergeContextsProjection
{
    /// <summary>Gets the error.</summary>
    public string? Error { get; init; }
    /// <summary>Gets the destination.</summary>
    public string Destination { get; init; } = null!;
}
