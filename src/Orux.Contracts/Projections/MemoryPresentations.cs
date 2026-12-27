namespace Orux.Contracts.Projections;

/// <summary>Projects discovery view data from memory presentations.</summary>
public sealed class MemoryPresentationsDiscoveryViewProjection
{
    /// <summary>Gets the record identifier.</summary>
    public string Id { get; init; } = null!;
    /// <summary>Gets the revision.</summary>
    public long Revision { get; init; }
}

/// <summary>Projects present data from memory presentations.</summary>
public sealed class PresentProjection
{
    /// <summary>Gets the count.</summary>
    public int Count { get; init; }
    /// <summary>Gets the bytes.</summary>
    public int Bytes { get; init; }
}

/// <summary>Projects procedure effort data from memory presentations.</summary>
public sealed class ProcedureEffortProjection
{
    /// <summary>Gets the record identifier.</summary>
    public string Id { get; init; } = null!;
    /// <summary>Gets the revision.</summary>
    public long Revision { get; init; }
    /// <summary>Gets the event.</summary>
    public string Event { get; init; } = null!;
}
