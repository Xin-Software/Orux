namespace Orux.Contracts.Projections;

/// <summary>Projects current checkpoint data from work checkpoints.</summary>
public sealed class CurrentCheckpointProjection
{
    /// <summary>Gets the event.</summary>
    public string Event { get; init; } = null!;
    /// <summary>Gets the body.</summary>
    public string Body { get; init; } = null!;
    /// <summary>Gets the position.</summary>
    public long Position { get; init; }
}
