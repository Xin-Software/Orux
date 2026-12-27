namespace Orux.Contracts.Projections;

/// <summary>Projects origin data from followup subjects.</summary>
public sealed class OriginProjection
{
    /// <summary>Gets the focus.</summary>
    public string? Focus { get; init; }
    /// <summary>Gets the objective.</summary>
    public string? Objective { get; init; }
    /// <summary>Gets the event.</summary>
    public string Event { get; init; } = null!;
    /// <summary>Gets the source.</summary>
    public string Source { get; init; } = null!;
    /// <summary>Indicates whether archived applies.</summary>
    public bool Archived { get; init; }
}
