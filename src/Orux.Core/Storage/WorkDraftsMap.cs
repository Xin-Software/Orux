namespace Orux.Core.Storage;

internal abstract class WorkDraftsMap
{
    internal abstract object? GetExpectedByRun(string? runId);
    internal abstract int DeleteCommitCheckpoint(string? runId);
    internal abstract int InsertDraftCheckpoint(
        string? runId,
        string body,
        string eventId,
        long expected);
}
