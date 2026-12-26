namespace Orux.Core.Storage;

internal abstract class WorkflowRevisionsMap
{
    internal abstract List<string> CallableRevisions();
    internal abstract object? GetBodyByVersion(string version);
    internal abstract int RecordDefinition(string version, string fileId, string body);
}
