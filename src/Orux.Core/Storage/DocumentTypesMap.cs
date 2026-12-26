namespace Orux.Core.Storage;

internal abstract class DocumentTypesMap
{
    internal abstract object? ReadAddType(string owner, string name);
    internal abstract object? ReadDocumentType(string owner, string name, long version);
    internal abstract object? ReadEnsurePersonalType(string name);
    internal abstract int InsertAddType(
        string owner,
        string name,
        long version,
        string? definition);
}
