namespace Orux.Core.Storage;

/// <summary>Defines storage operations for document types.</summary>
public abstract class DocumentTypesMap
{
    /// <summary>Reads document types data for add type.</summary>
    public abstract object? ReadAddType(string owner, string name);
    /// <summary>Reads document types data for document type.</summary>
    public abstract object? ReadDocumentType(string owner, string name, long version);
    /// <summary>Reads document types data for ensure personal type.</summary>
    public abstract object? ReadEnsurePersonalType(string name);
    /// <summary>Inserts document types data for add type.</summary>
    public abstract int InsertAddType(
        string owner,
        string name,
        long version,
        string? definition);
}
