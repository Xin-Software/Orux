namespace Orux.Core.Storage;

/// <summary>Defines storage operations for document exact.</summary>
public abstract class DocumentExactMap
{
    /// <summary>Deletes document exact data for revise document.</summary>
    public abstract int DeleteReviseDocument(string? editId);
    /// <summary>Inserts document exact data for index document.</summary>
    public abstract int InsertIndexDocument(string id, string? value);
}
