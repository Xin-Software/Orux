namespace Orux.Persistence.Sqlite;

[LedgerTable("OperatingPeriods")]
internal sealed partial class SqliteUsageStore
{
    public void RecordOperatingPeriod(long period, long? tokens, long? gbpNano) =>
        db.Execute(
            """
            INSERT OR REPLACE INTO operating_periods(period, tokens, gbp_nano) VALUES(@period,
                @tokens,@gbpNano)
            """,
            new { period, tokens, gbpNano });
}
