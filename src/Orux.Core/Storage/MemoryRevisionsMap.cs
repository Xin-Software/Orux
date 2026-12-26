namespace Orux.Core.Storage;

internal abstract class MemoryRevisionsMap
{
    internal abstract int Delete(long id);
    internal abstract int Insert(long memory, long revision, string text);
}
