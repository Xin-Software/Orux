using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    private void InitializeMemories()
    {
        writer.Exec(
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
            """
        );
    }

    /// <summary>Saves an operator memory against its source execution.</summary>
    public MemoryRevision SaveMemory(
        string owner,
        string run,
        string text,
        long expectedRevision
    )
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > 2048 || text.Contains('\0'))
            throw new ApiError(422, "invalid_memory");
        Catalog.Secrets.Reject(text);
        return writer.Write(
            () =>
            {
                const string source = "SELECT 1 FROM runs WHERE owner=$0 AND id=$1";
                if (writer.Scalar(source, owner, run) == null)
                    throw new ApiError(404, "unknown_run");
                writer.Exec(
                    "INSERT OR IGNORE INTO operator_memories(run,revision) VALUES($0,0)",
                    run
                );
                if (writer.Exec(
                    "UPDATE operator_memories SET revision=revision+1 WHERE run=$0 AND revision=$1",
                    run,
                    expectedRevision
                ) != 1)
                    throw new ApiError(409, "memory_conflict");
                long revision = expectedRevision + 1;
                object id = writer.Scalar("SELECT id FROM operator_memories WHERE run=$0", run)!;
                writer.Exec(
                    "INSERT INTO memory_revisions(memory,revision,document) "
                        + "VALUES($0,$1,json_object('text',$2))",
                    id,
                    revision,
                    text
                );
                writer.Exec(
                    "INSERT OR REPLACE INTO memory_search(rowid,content) VALUES($0,$1)",
                    id,
                    text
                );
                return new MemoryRevision(run, revision);
            }
        );
    }

    /// <summary>Removes the saved text and its revisions without changing the source run.</summary>
    public MemoryRevision ForgetMemory(string owner, string run, long expectedRevision) =>
        writer.Write(
            () =>
            {
                object id = writer.Scalar(
                    """
                    SELECT m.id FROM operator_memories m JOIN runs r ON m.run=r.id
                    JOIN memory_search s ON s.rowid=m.id
                    WHERE r.owner=$0 AND m.run=$1 AND m.revision=$2
                    """,
                    owner,
                    run,
                    expectedRevision
                ) ?? throw new ApiError(409, "memory_conflict");
                writer.Exec("DELETE FROM memory_search WHERE rowid=$0", id);
                writer.Exec("DELETE FROM memory_revisions WHERE memory=$0", id);
                // Preserve the revision so an old edit cannot recreate forgotten content.
                writer.Exec("UPDATE operator_memories SET revision=revision+1 WHERE id=$0", id);
                return new MemoryRevision(run, expectedRevision + 1);
            }
        );

    /// <summary>Finds current operator memories by literal phrase or recent activity.</summary>
    public MemoryPage SearchMemories(string owner, string query, string? run, long offset)
    {
        if (query.Contains('\0'))
            throw new ApiError(422, "invalid_query");
        bool recent = string.IsNullOrWhiteSpace(query);
        string phrase = "\"" + query.Replace("\"", "\"\"") + "\"";
        string filter = recent
            ? "ORDER BY v.created DESC,m.id DESC"
            : "AND memory_search MATCH $3 ORDER BY rank,m.id DESC";
        const int pageSize = 25;
        List<OperatorMemory> matches;
        lock (writer.Sync)
            matches = writer.Rows(
                """
                SELECT m.run,r.session,m.revision,json_extract(v.document,'$.text'),v.created
                FROM operator_memories m JOIN runs r ON r.id=m.run
                JOIN memory_revisions v ON v.memory=m.id AND v.revision=m.revision
                JOIN memory_search ON memory_search.rowid=m.id
                WHERE r.owner=$0 AND ($1 IS NULL OR m.run=$1)
                """ + " " + filter + $" LIMIT {pageSize + 1} OFFSET $2",
                r => new OperatorMemory(
                    r.GetString(0),
                    Text(r, 1),
                    r.GetInt64(2),
                    r.GetString(3),
                    r.GetString(4)
                ),
                recent ? [owner, run, offset] : [owner, run, offset, phrase]
            );
        if (matches.Count <= pageSize)
            return new(matches, null);
        matches.RemoveAt(pageSize);
        return new(matches, offset + pageSize);
    }
}
