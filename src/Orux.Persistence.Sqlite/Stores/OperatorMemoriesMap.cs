namespace Orux.Persistence.Sqlite;

internal sealed class OperatorMemoriesMap(SqliteWriteContext db)
{
    internal sealed class SearchMemoriesRow
    {
        internal string? Session { get; init; }
        internal string Run { get; init; } = null!;
        internal long Revision { get; init; }
        internal string Content { get; init; } = null!;
        internal string Created { get; init; } = null!;
    }

    internal long GetIdByRun(string run) =>
        db.Scalar<long>("SELECT id FROM operator_memories WHERE run=@run", new { run });

    internal long? FindVisibleId(string owner, string run, long expectedRevision) =>
        db.Scalar<long?>(
            """
            SELECT m.id FROM operator_memories m JOIN runs r ON m.run=r.id
            JOIN memory_search s ON s.rowid=m.id
            WHERE r.owner=@owner AND m.run=@run AND m.revision=@expectedRevision
            """,
            new { owner, run, expectedRevision });

    internal List<SearchMemoriesRow> SearchMemories(
        string owner,
        string? run,
        long offset,
        bool recent,
        string phrase,
        int limit)
    {
        string ordering = recent
            ? "ORDER BY v.created DESC,m.id DESC"
            : "AND memory_search MATCH @phrase ORDER BY rank,m.id DESC";
        return db.Query<SearchMemoriesRow>(
            $"""
            SELECT m.run,r.session,m.revision, json_extract(v.document,'$.text') AS Content,
                v.created
            FROM operator_memories m JOIN runs r ON r.id=m.run
            JOIN memory_revisions v ON v.memory=m.id AND v.revision=m.revision
            JOIN memory_search ON memory_search.rowid=m.id
            WHERE r.owner=@owner AND (@run IS NULL OR m.run=@run) {ordering} LIMIT @limit
                OFFSET @offset
            """,
            new { owner, run, offset, phrase, limit });
    }

    internal int Insert(string run) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO operator_memories(run,revision) VALUES(@run,0)
            """,
            new { run });

    internal int MarkForgotten(long id) =>
        db.Execute("UPDATE operator_memories SET revision=revision+1 WHERE id=@id", new { id });

    internal int AdvanceRevision(string run, long expectedRevision) =>
        db.Execute(
            """
            UPDATE operator_memories SET revision=revision+1 WHERE run=@run AND
                revision=@expectedRevision
            """,
            new { run, expectedRevision });
}
