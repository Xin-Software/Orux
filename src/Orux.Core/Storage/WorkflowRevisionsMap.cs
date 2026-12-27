namespace Orux.Core.Storage;

/// <summary>Defines storage operations for workflow revisions.</summary>
public abstract class WorkflowRevisionsMap
{
    /// <summary>Returns callable revisions for workflow revisions.</summary>
    public abstract List<string> CallableRevisions();
    /// <summary>Gets body by version.</summary>
    public abstract object? GetBodyByVersion(string version);
    /// <summary>Records definition.</summary>
    public abstract int RecordDefinition(string version, string fileId, string body);
}
