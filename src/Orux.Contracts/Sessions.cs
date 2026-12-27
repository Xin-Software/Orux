using System.Text.Json.Serialization;

namespace Orux.Contracts;

/// <summary>Describes the most recent execution in a session list.</summary>
public sealed record SessionRunSummary(string Workflow, string State, string Created);

/// <summary>Identifies a run session and its associated workflow.</summary>
/// <param name="SessionId">The session identifier.</param>
/// <param name="Workflow">The workflow identifier.</param>
/// <param name="Revision">The session revision.</param>
/// <param name="WorkflowVersion">The selected workflow version, if available.</param>
public sealed record RunSession(
    string SessionId,
    string Workflow,
    long Revision,
    string? WorkflowVersion = null)
{
    /// <summary>Gets the uncertain execution holding this session.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? BlockingRunId { get; init; }

    /// <summary>Gets the latest run when listing sessions with activity.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SessionRunSummary? LatestRun { get; init; }

    /// <summary>Gets the selected execution environment.</summary>
    public string? EnvironmentId { get; init; }
    /// <summary>Indicates whether the session tests a specific draft.</summary>
    public bool Draft { get; init; }

    /// <summary>Gets the optional display title.</summary>
    public string? Title { get; init; }

    /// <summary>Gets whether the session has been archived.</summary>
    public bool Archived { get; init; }

    /// <summary>Gets the entry value associated with the session.</summary>
    public object? Entry { get; init; }

    /// <summary>Gets the associated workspace identifier, if present.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? WorkspaceId { get; init; }

    /// <summary>Gets whether the session is a workspace session.</summary>
    public bool Workspace { get; init; }
}
