namespace Orux.Contracts.Projections;

/// <summary>Projects child sessions data from child sessions.</summary>
public sealed class ChildSessionsProjection
{
    /// <summary>Gets the environment.</summary>
    public string? Environment { get; init; }
    /// <summary>Gets the name.</summary>
    public string Name { get; init; } = null!;
    /// <summary>Gets the session.</summary>
    public string Session { get; init; } = null!;
    /// <summary>Indicates whether closed applies.</summary>
    public bool Closed { get; init; }
}
