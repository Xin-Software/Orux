namespace Orux.Core.Storage;

internal abstract class WorkflowHistoryMap
{
    internal abstract List<string> HistoryVersions(string id);
    internal abstract long? IsPublished(string id, string version);
    internal abstract int RecordDefinition(string fileId, string version, string published);
}
