namespace Orux.Core.Storage;

/// <summary>Defines storage operations for memory search.</summary>
public abstract class MemorySearchMap
{
    /// <summary>Returns delete for memory search.</summary>
    public abstract int Delete(long id);
    /// <summary>Returns insert for memory search.</summary>
    public abstract int Insert(long rowid, string content);
}
