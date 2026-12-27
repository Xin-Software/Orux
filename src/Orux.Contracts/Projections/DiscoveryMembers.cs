namespace Orux.Contracts.Projections;

/// <summary>Projects discovery view data from discovery members.</summary>
public sealed class DiscoveryMembersDiscoveryViewProjection
{
    /// <summary>Gets the reply.</summary>
    public string? Reply { get; init; }
    /// <summary>Gets the event.</summary>
    public string Event { get; init; } = null!;
    /// <summary>Gets the run.</summary>
    public string Run { get; init; } = null!;
    /// <summary>Gets the message.</summary>
    public string Message { get; init; } = null!;
}
