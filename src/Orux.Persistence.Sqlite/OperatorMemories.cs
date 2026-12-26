using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    private void InitializeMemories()
    {
        writer.Execute(
            """
            CREATE TABLE IF NOT EXISTS operator_memories(
                id INTEGER PRIMARY KEY,
                run TEXT NOT NULL UNIQUE REFERENCES runs(id),
                revision INTEGER NOT NULL
            );
            CREATE TABLE IF NOT EXISTS memory_revisions(
                memory INTEGER NOT NULL REFERENCES operator_memories(id),
                revision INTEGER NOT NULL,
                document TEXT NOT NULL CHECK(json_valid(document)),
                created TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP,
                PRIMARY KEY(memory,revision)
            );
            CREATE VIRTUAL TABLE IF NOT EXISTS memory_search USING fts5(content);
            """);
    }

    /// <summary>Saves an operator memory against its source execution.</summary>
    public MemoryRevision SaveMemory(
        string owner,
        string run,
        string text,
        long expectedRevision)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > 2048 || text.Contains('\0'))
            throw new ApiError(422, "invalid_memory");
        Catalog.Secrets.Reject(text);
        return writer.Write(() => writer.Memory.Save(owner, run, text, expectedRevision));
    }

    /// <summary>Removes the saved text and revisions without changing the source run.</summary>
    public MemoryRevision ForgetMemory(string owner, string run, long expectedRevision) =>
        writer.Memory.Forget(owner, run, expectedRevision);

    /// <summary>Finds current operator memories by literal phrase or recent activity.</summary>
    public MemoryPage SearchMemories(string owner, string query, string? run, long offset) =>
        writer.Memory.Search(owner, query, run, offset);
}
