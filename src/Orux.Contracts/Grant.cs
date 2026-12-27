namespace Orux.Contracts;

/// <summary>Carries command binding data.</summary>
public sealed record CommandBinding(string WorkflowVersion, string EnvironmentId);

/// <summary>Carries grant scope data.</summary>
public sealed record GrantScope(string Operation, string Resource);

/// <summary>Carries grant data.</summary>
public sealed record Grant(
    string Id,
    string? ParentId,
    long ExpiresAt,
    bool CanIssue,
    GrantScope[] Scopes,
    string? BrainVersion,
    int RemainingInputs,
    bool Revoked,
    int Depth)
{
    /// <summary>Requests the  operation.</summary>
    public CommandBinding? Command { get; init; }
    /// <summary>Indicates whether approve custom brain applies.</summary>
    public bool ApproveCustomBrain { get; init; }
    /// <summary>Indicates whether active applies.</summary>
    public bool Active => !Revoked && ExpiresAt > DateTimeOffset.UtcNow.ToUnixTimeSeconds();
}
