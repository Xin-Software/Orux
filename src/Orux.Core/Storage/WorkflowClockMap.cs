namespace Orux.Core.Storage;

/// <summary>Defines storage operations for workflow clock.</summary>
public abstract class WorkflowClockMap
{
    /// <summary>Returns last revision for workflow clock.</summary>
    public abstract object? LastRevision();
    /// <summary>Returns trim clock for workflow clock.</summary>
    public abstract int TrimClock(long revision);
    /// <summary>Inserts workflow clock data for draft.</summary>
    public abstract int InsertDraft();
}
