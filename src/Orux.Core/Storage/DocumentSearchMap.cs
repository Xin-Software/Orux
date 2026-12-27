namespace Orux.Core.Storage;

/// <summary>Defines storage operations for document search.</summary>
public abstract class DocumentSearchMap
{
    /// <summary>Deletes document search data for forget document.</summary>
    public abstract int DeleteForgetDocument(string id);
    /// <summary>Inserts document search data for index document.</summary>
    public abstract int InsertIndexDocument(string id, string payload);
}
