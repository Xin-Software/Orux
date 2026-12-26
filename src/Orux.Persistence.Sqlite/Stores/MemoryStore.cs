using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed class MemoryStore(SqliteWriteContext db)
{
    private OperatorMemoriesMap OperatorMemories { get; } = new(db);
    private MemoryRevisionsMap MemoryRevisions { get; } = new(db);
    private MemorySearchMap MemorySearch { get; } = new(db);

    internal MemoryRevision Save(string owner, string run, string text, long expectedRevision)
    {
        if (db.Execution.Runs.FindSourceRun(owner, run) == null)
            throw new ApiError(404, "unknown_run");
        OperatorMemories.Insert(run);
        if (OperatorMemories.AdvanceRevision(run, expectedRevision) != 1)
            throw new ApiError(409, "memory_conflict");
        long revision = expectedRevision + 1;
        long id = OperatorMemories.GetIdByRun(run);
        MemoryRevisions.Insert(id, revision, text);
        MemorySearch.Insert(id, text);
        return new MemoryRevision(run, revision);
    }

    /// <summary>Removes the saved text and its revisions without changing the source run.</summary>
    internal MemoryRevision Forget(string owner, string run, long expectedRevision) =>
        db.Write(
            () =>
            {
                long id = OperatorMemories.FindVisibleId(
                                owner,
                                run,
                                expectedRevision) ?? throw new ApiError(409, "memory_conflict");
                MemorySearch.Delete(id);
                MemoryRevisions.Delete(id);
                // Preserve the revision so an old edit cannot recreate forgotten content.
                OperatorMemories.MarkForgotten(id);
                return new MemoryRevision(run, expectedRevision + 1);
            });

    /// <summary>Finds current operator memories by literal phrase or recent activity.</summary>
    internal MemoryPage Search(
        string owner,
        string query,
        string? run,
        long offset,
        int pageSize = 25)
    {
        if (query.Contains('\0'))
            throw new ApiError(422, "invalid_query");
        bool recent = string.IsNullOrWhiteSpace(query);
        string phrase = "\"" + query.Replace("\"", "\"\"") + "\"";
        List<OperatorMemory> matches;
        lock (db.Sync)
            matches = OperatorMemories.SearchMemories(
                          owner,
                          run,
                          offset,
                          recent,
                          phrase,
                          pageSize + 1)
                .Select(row => new OperatorMemory(
                    row.Run,
                    row.Session,
                    row.Revision,
                    row.Content,
                    row.Created))
                .ToList();
        if (matches.Count <= pageSize)
            return new(matches, null);
        matches.RemoveAt(pageSize);
        return new(matches, offset + pageSize);
    }

    /// <summary>Saves an operator memory against its source execution.</summary>
    internal MemoryRevision SaveMemory(
        Catalog catalog,
        string owner,
        string run,
        string text,
        long expectedRevision)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > 2048 || text.Contains('\0'))
            throw new ApiError(422, "invalid_memory");
        catalog.Secrets.Reject(text);
        return db.Write(() => Save(owner, run, text, expectedRevision));
    }

    internal void Initialize()
    {
        db.Execute(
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
}
