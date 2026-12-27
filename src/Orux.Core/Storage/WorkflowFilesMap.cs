namespace Orux.Core.Storage;

/// <summary>Defines storage operations for workflow files.</summary>
public abstract class WorkflowFilesMap
{
    /// <summary>Returns published bodies for workflow files.</summary>
    public abstract List<string> PublishedBodies();
    /// <summary>Returns files for workflow files.</summary>
    public abstract List<WorkflowFileReference> Files();
    /// <summary>Returns remove for workflow files.</summary>
    public abstract int Remove(string id);
    /// <summary>Records definition.</summary>
    public abstract int RecordDefinition(string fileId, string version, string path);
}
