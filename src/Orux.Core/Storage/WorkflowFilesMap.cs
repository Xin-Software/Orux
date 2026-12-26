namespace Orux.Core.Storage;

internal abstract class WorkflowFilesMap
{
    internal abstract List<string> PublishedBodies();
    internal abstract List<WorkflowFileReference> Files();
    internal abstract int Remove(string id);
    internal abstract int RecordDefinition(string fileId, string version, string path);
}
