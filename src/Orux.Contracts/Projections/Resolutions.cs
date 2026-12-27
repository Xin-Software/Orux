namespace Orux.Contracts.Projections;

/// <summary>Projects resolved data from resolutions.</summary>
public sealed class ResolvedProjection
{
    /// <summary>Gets the type.</summary>
    public string Type { get; init; } = null!;
    /// <summary>Gets the record identifier.</summary>
    public string Id { get; init; } = null!;
    /// <summary>Gets the revision.</summary>
    public string Revision { get; init; } = null!;
}
