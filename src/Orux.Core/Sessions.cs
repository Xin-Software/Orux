using System.Text.Json.Serialization;

namespace Orux.Core;

/// <summary>Describes the runtime and filesystem grants for an environment.</summary>
public sealed record EnvironmentPolicy(
    string Provider,
    string? Workspace,
    string Access,
    string Network = "none",
    string Runtime = "Python 3",
    Dictionary<string, string>? Shared = null,
    int TimeoutSeconds = 30)
{
    /// <summary>Checks the components of a relative shared directory.</summary>
    public static bool ValidLocation(string location) =>
        location.Length <= 256
        && location
            .Split('/')
            .All(
                part =>
                part.Length is > 0 and <= 64
                && !part.EndsWith('.')
                && part.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_'));
}

/// <summary>Identifies the environment revision and effective access for a run.</summary>
public sealed record EnvironmentAccess(
    string Session,
    string Environment,
    string Revision,
    string? Workspace,
    bool Write,
    bool PotentiallyModified,
    string? Subdirectory = null)
{
    /// <summary>Gets the network policy for the selected environment revision.</summary>
    public string Network { get; init; } = "none";
}

/// <summary>Reports checkout ownership and resource generations.</summary>
public sealed record CheckoutStatus(
    bool Held,
    bool Waiting,
    bool PotentiallyModified,
    Dictionary<string, long> Generations);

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

    /// <summary>Validates a label and preserves fields that the owner omitted.</summary>
    public RunSession WithLabel(string? title, bool? archived, ProtectedValues secrets)
    {
        if (title != null)
        {
            if (title.Length > 96 || title.Any(char.IsControl))
                throw new ApiError(422, "invalid_session_title");
            secrets.Reject(title);
        }
        return this with { Title = title?.Trim() ?? Title, Archived = archived ?? Archived };
    }
}
