namespace Orux.Contracts.Projections;

/// <summary>Projects provider snapshot current data from snapshot providers.</summary>
public sealed class ProviderSnapshotCurrentProjection
{
    /// <summary>Gets the provider.</summary>
    public string Provider { get; init; } = null!;
    /// <summary>Gets the revision.</summary>
    public string Revision { get; init; } = null!;
}
