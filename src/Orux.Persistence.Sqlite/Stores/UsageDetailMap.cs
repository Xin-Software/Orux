namespace Orux.Persistence.Sqlite;

internal sealed class UsageDetailMap(SqliteWriteContext db)
{
    internal int InsertSettleReported(string attempt, long? cached, long? reasoning) =>
        db.Execute(
            """
            INSERT INTO usage_detail(attempt, cached, reasoning) VALUES(@attempt,@cached,
                @reasoning)
            """,
            new { attempt, cached, reasoning });
}
