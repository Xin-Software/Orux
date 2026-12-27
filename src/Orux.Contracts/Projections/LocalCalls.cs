namespace Orux.Contracts.Projections;

/// <summary>Projects tool evidence data from local calls.</summary>
public sealed class ToolEvidenceProjection
{
    /// <summary>Gets the result.</summary>
    public string? Result { get; init; }
    /// <summary>Gets the evidence availability.</summary>
    public string EvidenceAvailability { get; init; } = null!;
}

/// <summary>Projects recent commands data from local calls.</summary>
public sealed class RecentCommandsProjection
{
    /// <summary>Gets the settled.</summary>
    public string? Settled { get; init; }
    /// <summary>Gets the exit code.</summary>
    public int? ExitCode { get; init; }
    /// <summary>Gets the record identifier.</summary>
    public string Id { get; init; } = null!;
    /// <summary>Gets the status.</summary>
    public string Status { get; init; } = null!;
    /// <summary>Gets the started.</summary>
    public string Started { get; init; } = null!;
}

/// <summary>Projects transcript data from local calls.</summary>
public sealed class TranscriptProjection
{
    /// <summary>Gets the result.</summary>
    public string? Result { get; init; }
    /// <summary>Gets the reason.</summary>
    public string? Reason { get; init; }
    /// <summary>Gets the revision.</summary>
    public long? Revision { get; init; }
    /// <summary>Gets the record identifier.</summary>
    public string Id { get; init; } = null!;
    /// <summary>Gets the prompt.</summary>
    public string Prompt { get; init; } = null!;
    /// <summary>Gets the state.</summary>
    public string State { get; init; } = null!;
    /// <summary>Gets the tools.</summary>
    public string Tools { get; init; } = null!;
    /// <summary>Indicates whether omitted applies.</summary>
    public bool Omitted { get; init; }
    /// <summary>Gets the invocations.</summary>
    public string Invocations { get; init; } = null!;
}
