namespace Orux.Contracts.Projections;

/// <summary>Projects opportunities data from opportunity cues.</summary>
public sealed class OpportunityCuesOpportunitiesProjection
{
    /// <summary>Gets the reply.</summary>
    public string? Reply { get; init; }
    /// <summary>Gets the focus.</summary>
    public string? Focus { get; init; }
    /// <summary>Gets the origin.</summary>
    public string Origin { get; init; } = null!;
    /// <summary>Gets the reason.</summary>
    public string Reason { get; init; } = null!;
}
