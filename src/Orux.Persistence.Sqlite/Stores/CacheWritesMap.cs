namespace Orux.Persistence.Sqlite;

internal sealed class CacheWritesMap(SqliteWriteContext db)
{
    internal int InsertRecordWrites(string attempt, long total, long? brief, long? extended) =>
        db.Execute(
            """
            INSERT INTO cache_writes(attempt, total, brief, extended) VALUES(@attempt,@total,
                @brief,@extended)
            """,
            new { attempt, total, brief, extended });
}
