using System.Text.Json.Serialization;

namespace Orux.Core;

/// <summary>Identifies a run session and its associated workflow.</summary>
/// <param name="SessionId">The session identifier.</param>
/// <param name="Workflow">The workflow identifier.</param>
/// <param name="Revision">The session revision.</param>
/// <param name="WorkflowVersion">The selected workflow version, if available.</param>
public sealed record RunSession(
    string SessionId,
    string Workflow,
    long Revision,
    string? WorkflowVersion = null
)
{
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
