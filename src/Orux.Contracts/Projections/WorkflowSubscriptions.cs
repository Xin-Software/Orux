namespace Orux.Contracts.Projections;

/// <summary>Projects outstanding work data from workflow subscriptions.</summary>
public sealed class OutstandingWorkProjection
{
    /// <summary>Gets the record identifier.</summary>
    public string Id { get; init; } = null!;
    /// <summary>Gets the state.</summary>
    public string State { get; init; } = null!;
}

/// <summary>Projects workflow subscriptions data from workflow subscriptions.</summary>
public sealed class WorkflowSubscriptionsProjection
{
    /// <summary>Gets the record identifier.</summary>
    public string Id { get; init; } = null!;
    /// <summary>Gets the state.</summary>
    public string State { get; init; } = null!;
    /// <summary>Gets the parent.</summary>
    public string Parent { get; init; } = null!;
    /// <summary>Gets the session.</summary>
    public string Session { get; init; } = null!;
    /// <summary>Gets the version.</summary>
    public string Version { get; init; } = null!;
}
