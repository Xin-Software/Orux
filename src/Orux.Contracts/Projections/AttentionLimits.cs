namespace Orux.Contracts.Projections;

/// <summary>Projects limits for attention data from attention limits.</summary>
public sealed class LimitsForAttentionProjection
{
    /// <summary>Gets the contexts.</summary>
    public long Contexts { get; init; }
    /// <summary>Gets the bytes.</summary>
    public long Bytes { get; init; }
}
