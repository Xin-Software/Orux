namespace Orux.Contracts.Projections;

/// <summary>Counts published definitions, active runs and pending questions.</summary>
public sealed class StatusProjection
{
    /// <summary>Gets the published.</summary>
    public long Published { get; init; }
    /// <summary>Gets the active.</summary>
    public long Active { get; init; }
    /// <summary>Gets the pending.</summary>
    public long Pending { get; init; }
}

/// <summary>Projects current work data from runs.</summary>
public sealed class CurrentWorkProjection
{
    /// <summary>Gets the state.</summary>
    public string State { get; init; } = null!;
    /// <summary>Indicates whether pending applies.</summary>
    public bool Pending { get; init; }
}

/// <summary>Projects history data from runs.</summary>
public sealed class HistoryProjection
{
    /// <summary>Gets the record identifier.</summary>
    public string Id { get; init; } = null!;
    /// <summary>Gets the state.</summary>
    public string State { get; init; } = null!;
}

/// <summary>Projects executions data from runs.</summary>
public sealed class ExecutionsProjection
{
    /// <summary>Gets the record identifier.</summary>
    public string Id { get; init; } = null!;
    /// <summary>Gets the size.</summary>
    public long Size { get; init; }
}

/// <summary>Projects execution data from runs.</summary>
public sealed class ExecutionProjection
{
    /// <summary>Gets the checkpoint at.</summary>
    public string? CheckpointAt { get; init; }
    /// <summary>Gets the parent.</summary>
    public string? Parent { get; init; }
    /// <summary>Gets the visit.</summary>
    public string? Visit { get; init; }
    /// <summary>Gets the updated.</summary>
    public string Updated { get; init; } = null!;
}

/// <summary>Projects selected workspace data from runs.</summary>
public sealed class SelectedWorkspaceProjection
{
    /// <summary>Gets the holder.</summary>
    public string? Holder { get; init; }
    /// <summary>Gets the environment.</summary>
    public string? Environment { get; init; }
    /// <summary>Gets the workspace.</summary>
    public string Workspace { get; init; } = null!;
    /// <summary>Gets the revision.</summary>
    public string Revision { get; init; } = null!;
}

/// <summary>Projects admission receipt data from runs.</summary>
public sealed class AdmissionReceiptProjection
{
    /// <summary>Gets the parent session.</summary>
    public string? ParentSession { get; init; }
    /// <summary>Gets the session.</summary>
    public string Session { get; init; } = null!;
    /// <summary>Gets the version.</summary>
    public string Version { get; init; } = null!;
}

/// <summary>Projects resolve environment data from runs.</summary>
public sealed class ResolveEnvironmentProjection
{
    /// <summary>Gets the session.</summary>
    public string Session { get; init; } = null!;
    /// <summary>Gets the environment.</summary>
    public string Environment { get; init; } = null!;
    /// <summary>Gets the revision.</summary>
    public string Revision { get; init; } = null!;
}

/// <summary>Projects checkout tree data from runs.</summary>
public sealed class CheckoutTreeProjection
{
    /// <summary>Gets the record identifier.</summary>
    public string Id { get; init; } = null!;
    /// <summary>Gets the state.</summary>
    public string State { get; init; } = null!;
    /// <summary>Indicates whether quiet applies.</summary>
    public bool Quiet { get; init; }
    /// <summary>Indicates whether busy applies.</summary>
    public bool Busy { get; init; }
}

/// <summary>Projects expire executions data from runs.</summary>
public sealed class ExpireExecutionsProjection
{
    /// <summary>Gets the record identifier.</summary>
    public string Id { get; init; } = null!;
    /// <summary>Gets the state.</summary>
    public string State { get; init; } = null!;
}

/// <summary>Provides pinned limits operations.</summary>
public sealed class PinnedLimitsProjection
{
    /// <summary>Gets the calls.</summary>
    public int Calls { get; init; }
    /// <summary>Gets the tools.</summary>
    public int Tools { get; init; }
    /// <summary>Gets the activities.</summary>
    public int Activities { get; init; }
}
