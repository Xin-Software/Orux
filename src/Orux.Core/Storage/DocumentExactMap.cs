namespace Orux.Core.Storage;

internal abstract class DocumentExactMap
{
    internal abstract int DeleteReviseDocument(string? editId);
    internal abstract int InsertIndexDocument(string id, string? value);
}
