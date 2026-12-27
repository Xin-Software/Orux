namespace Orux.Core.Storage;

/// <summary>Defines storage operations for workflow history.</summary>
public abstract class WorkflowHistoryMap
{
    /// <summary>Returns history versions for workflow history.</summary>
    public abstract List<string> HistoryVersions(string id);
    /// <summary>Checks whether the workflow history is published.</summary>
    public abstract long? IsPublished(string id, string version);
    /// <summary>Records definition.</summary>
    public abstract int RecordDefinition(string fileId, string version, string published);
}
