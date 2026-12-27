namespace Orux.Core.Storage;

/// <summary>Defines storage operations for work drafts.</summary>
public abstract class WorkDraftsMap
{
    /// <summary>Gets expected by run.</summary>
    public abstract object? GetExpectedByRun(string? runId);
    /// <summary>Deletes work drafts data for commit checkpoint.</summary>
    public abstract int DeleteCommitCheckpoint(string? runId);
    /// <summary>Inserts work drafts data for draft checkpoint.</summary>
    public abstract int InsertDraftCheckpoint(
        string? runId,
        string body,
        string eventId,
        long expected);
}
