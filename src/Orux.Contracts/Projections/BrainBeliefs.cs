namespace Orux.Contracts.Projections;

/// <summary>Projects beliefs data from brain beliefs.</summary>
public sealed class BeliefsProjection
{
    /// <summary>Gets the run.</summary>
    public string? Run { get; init; }
    /// <summary>Gets the belief.</summary>
    public string? Belief { get; init; }
    /// <summary>Gets the opposed.</summary>
    public string? Opposed { get; init; }
    /// <summary>Gets the record identifier.</summary>
    public string Id { get; init; } = null!;
    /// <summary>Gets the events.</summary>
    public string Events { get; init; } = null!;
    /// <summary>Gets the state.</summary>
    public string State { get; init; } = null!;
}

/// <summary>Projects recall beliefs data from brain beliefs.</summary>
public sealed class RecallBeliefsProjection
{
    /// <summary>Gets the topic.</summary>
    public string Topic { get; init; } = null!;
    /// <summary>Gets the run.</summary>
    public string Run { get; init; } = null!;
    /// <summary>Gets the reply.</summary>
    public string Reply { get; init; } = null!;
    /// <summary>Gets the event.</summary>
    public string Event { get; init; } = null!;
}
