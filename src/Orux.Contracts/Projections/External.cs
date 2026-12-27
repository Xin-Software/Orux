namespace Orux.Contracts.Projections;

/// <summary>Projects external status data from external.</summary>
public sealed class ExternalStatusProjection
{
    /// <summary>Gets the remote.</summary>
    public string? Remote { get; init; }
    /// <summary>Gets the checkpoint.</summary>
    public string? Checkpoint { get; init; }
    /// <summary>Gets the revision.</summary>
    public string Revision { get; init; } = null!;
    /// <summary>Gets the polls.</summary>
    public int Polls { get; init; }
}
