namespace Orux.Contracts.Projections;

/// <summary>Projects route focus data from focus pins.</summary>
public sealed class RouteFocusProjection
{
    /// <summary>Gets the focus.</summary>
    public string Focus { get; init; } = null!;
    /// <summary>Gets the objective.</summary>
    public string Objective { get; init; } = null!;
}
