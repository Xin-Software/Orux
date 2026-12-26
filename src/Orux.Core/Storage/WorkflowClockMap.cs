namespace Orux.Core.Storage;

internal abstract class WorkflowClockMap
{
    internal abstract object? LastRevision();
    internal abstract int TrimClock(long revision);
    internal abstract int InsertDraft();
}
