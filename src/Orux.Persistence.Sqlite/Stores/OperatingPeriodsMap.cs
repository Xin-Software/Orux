namespace Orux.Persistence.Sqlite;

internal sealed class OperatingPeriodsMap(SqliteWriteContext db)
{
    internal int InsertReserveAttempt(long period, long? tokens, long? gbpNano) =>
        db.Execute(
            """
            INSERT OR REPLACE INTO operating_periods(period, tokens, gbp_nano) VALUES(@period,
                @tokens,@gbpNano)
            """,
            new { period, tokens, gbpNano });
}
