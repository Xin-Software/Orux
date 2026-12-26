namespace Orux.Core.Storage;

internal abstract class MemorySearchMap
{
    internal abstract int Delete(long id);
    internal abstract int Insert(long rowid, string content);
}
