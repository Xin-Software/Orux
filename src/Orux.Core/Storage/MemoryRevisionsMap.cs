namespace Orux.Core.Storage;

/// <summary>Defines storage operations for memory revisions.</summary>
public abstract class MemoryRevisionsMap
{
    /// <summary>Returns delete for memory revisions.</summary>
    public abstract int Delete(long id);
    /// <summary>Returns insert for memory revisions.</summary>
    public abstract int Insert(long memory, long revision, string text);
}
