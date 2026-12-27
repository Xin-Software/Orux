namespace Orux.Contracts.Projections;

/// <summary>Projects brain resources data from brain origins.</summary>
public sealed class BrainResourcesProjection
{
    /// <summary>Gets the environment.</summary>
    public string? Environment { get; init; }
    /// <summary>Gets the revision.</summary>
    public string? Revision { get; init; }
    /// <summary>Gets the parent.</summary>
    public string? Parent { get; init; }
    /// <summary>Gets the item.</summary>
    public string? Item { get; init; }
    /// <summary>Gets the record identifier.</summary>
    public string Id { get; init; } = null!;
    /// <summary>Gets the workflow.</summary>
    public string Workflow { get; init; } = null!;
    /// <summary>Gets the version.</summary>
    public string Version { get; init; } = null!;
    /// <summary>Gets the state.</summary>
    public string State { get; init; } = null!;
    /// <summary>Gets the created.</summary>
    public string Created { get; init; } = null!;
    /// <summary>Gets the updated.</summary>
    public string Updated { get; init; } = null!;
    /// <summary>Gets the run.</summary>
    public string Run { get; init; } = null!;
    /// <summary>Gets the event.</summary>
    public string Event { get; init; } = null!;
    /// <summary>Gets the layer.</summary>
    public string Layer { get; init; } = null!;
}

/// <summary>Projects find initiator data from brain origins.</summary>
public sealed class FindInitiatorProjection
{
    /// <summary>Gets the event.</summary>
    public string Event { get; init; } = null!;
    /// <summary>Gets the run.</summary>
    public string Run { get; init; } = null!;
}
