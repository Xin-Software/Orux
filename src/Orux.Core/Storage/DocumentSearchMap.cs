namespace Orux.Core.Storage;

internal abstract class DocumentSearchMap
{
    internal abstract int DeleteForgetDocument(string id);
    internal abstract int InsertIndexDocument(string id, string payload);
}
