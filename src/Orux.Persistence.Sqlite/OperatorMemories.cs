using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class DocumentQueries
{
    /// <summary>Saves an operator memory against its source execution.</summary>
    public MemoryRevision SaveMemory(
        string owner,
        string run,
        string text,
        long expectedRevision) =>
        writer.Memory.SaveMemory(Catalog, owner, run, text, expectedRevision);

    /// <summary>Removes the saved text and revisions without changing the source run.</summary>
    public MemoryRevision ForgetMemory(string owner, string run, long expectedRevision) =>
        writer.Memory.Forget(owner, run, expectedRevision);

    /// <summary>Finds current operator memories by literal phrase or recent activity.</summary>
    public MemoryPage SearchMemories(string owner, string query, string? run, long offset) =>
        writer.Memory.Search(owner, query, run, offset);
}
