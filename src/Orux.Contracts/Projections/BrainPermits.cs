namespace Orux.Contracts.Projections;

/// <summary>Projects permits data from brain permits.</summary>
public sealed class PermitsProjection
{
    /// <summary>Gets the environment.</summary>
    public string? Environment { get; init; }
    /// <summary>Gets the revision.</summary>
    public string? Revision { get; init; }
    /// <summary>Gets the expires.</summary>
    public long? Expires { get; init; }
    /// <summary>Gets the workflow.</summary>
    public string Workflow { get; init; } = null!;
    /// <summary>Gets the version.</summary>
    public string Version { get; init; } = null!;
}
