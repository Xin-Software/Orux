namespace Orux.Core.Storage;

/// <summary>Defines storage operations for document versions.</summary>
public abstract class DocumentVersionsMap
{
    /// <summary>Inserts document versions data for write document.</summary>
    public abstract int InsertWriteDocument(
        string id,
        long revision,
        int version,
        string payload,
        string links);
}
