namespace Orux.Core.Storage;

/// <summary>Defines storage operations for sessions.</summary>
public abstract class SessionsMap
{
    /// <summary>Projects session data from sessions.</summary>
    public sealed class SessionRow
    {
        /// <summary>Gets the environment.</summary>
        public string? Environment { get; init; }
        /// <summary>Gets the title.</summary>
        public string? Title { get; init; }
        /// <summary>Gets the workspace.</summary>
        public string? Workspace { get; init; }
        /// <summary>Gets the version.</summary>
        public string? Version { get; init; }
        /// <summary>Gets the workflow.</summary>
        public string Workflow { get; init; } = null!;
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the revision.</summary>
        public long Revision { get; init; }
        /// <summary>Indicates whether archived applies.</summary>
        public bool Archived { get; init; }
        /// <summary>Gets the latest workflow.</summary>
        public string? LatestWorkflow { get; init; }
        /// <summary>Gets the state.</summary>
        public string State { get; init; } = null!;
        /// <summary>Gets the created.</summary>
        public string Created { get; init; } = null!;
    }

    /// <summary>Returns count for sessions.</summary>
    public abstract long Count();
    /// <summary>Returns session for sessions.</summary>
    public abstract List<SessionRow> Session(string owner, string id);
    /// <summary>Returns list for sessions.</summary>
    public abstract List<SessionRow> List(string owner, bool archived);
    /// <summary>Carries new session data.</summary>
    public sealed record NewSession(
        string Id,
        string Owner,
        string Workflow,
        string? DraftVersion,
        string? Workspace,
        string? WorkspaceRevision,
        string? Environment,
        string? EnvironmentRevision);

    /// <summary>Returns insert for sessions.</summary>
    public abstract void Insert(NewSession session);
    /// <summary>Updates sessions data for publish context.</summary>
    public abstract int UpdatePublishContext(string session);
    /// <summary>Sets label.</summary>
    public abstract void SetLabel(string id, string? title, bool archived);
    /// <summary>Pins environment.</summary>
    public abstract void PinEnvironment(string id, string environment, string revision);
    /// <summary>Marks brain session.</summary>
    public abstract void MarkBrainSession(string id);
    /// <summary>Checks for matching session records in sessions.</summary>
    public abstract long? HasSession(string id);
    /// <summary>Reads sessions data for protected workflow.</summary>
    public abstract long? ReadProtectedWorkflow(string id);
    /// <summary>Gets environment by session.</summary>
    public abstract string? GetEnvironmentBySession(string id);
    /// <summary>Gets revision by session.</summary>
    public abstract string? GetRevisionBySession(string id);
    /// <summary>Reads sessions data for objective progress.</summary>
    public abstract string? ReadObjectiveProgress(string run);
    /// <summary>Reads sessions data for session profile.</summary>
    public abstract string? ReadSessionProfile(string id);
    /// <summary>Returns request for sessions.</summary>
    public abstract List<string> Request(string session);
}
