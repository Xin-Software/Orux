namespace Orux.Core.Storage;

internal abstract class DocumentVersionsMap
{
    internal abstract int InsertWriteDocument(
        string id,
        long revision,
        int version,
        string payload,
        string links);
}
