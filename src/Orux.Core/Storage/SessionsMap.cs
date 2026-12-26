namespace Orux.Core.Storage;

internal abstract class SessionsMap
{
    internal sealed class SessionRow
    {
        internal string? Environment { get; init; }
        internal string? Title { get; init; }
        internal string? Workspace { get; init; }
        internal string? Version { get; init; }
        internal string Workflow { get; init; } = null!;
        internal string Id { get; init; } = null!;
        internal long Revision { get; init; }
        internal bool Archived { get; init; }
        internal string? LatestWorkflow { get; init; }
        internal string State { get; init; } = null!;
        internal string Created { get; init; } = null!;
    }

    internal abstract long Count();
    internal abstract List<SessionRow> Session(string owner, string id);
    internal abstract List<SessionRow> List(string owner, bool archived);
    internal sealed record NewSession(
        string Id,
        string Owner,
        string Workflow,
        string? DraftVersion,
        string? Workspace,
        string? WorkspaceRevision,
        string? Environment,
        string? EnvironmentRevision);

    internal abstract void Insert(NewSession session);
    internal abstract int UpdatePublishContext(string session);
    internal abstract void SetLabel(string id, string? title, bool archived);
    internal abstract void PinEnvironment(string id, string environment, string revision);
    internal abstract void MarkBrainSession(string id);
    internal abstract long? HasSession(string id);
    internal abstract long? ReadProtectedWorkflow(string id);
    internal abstract string? GetEnvironmentBySession(string id);
    internal abstract string? GetRevisionBySession(string id);
    internal abstract string? ReadObjectiveProgress(string run);
    internal abstract string? ReadSessionProfile(string id);
    internal abstract List<string> Request(string session);
}
