namespace Orux.Persistence.Sqlite;

internal sealed class OutputLimitsMap(SqliteWriteContext db)
{
    internal int InsertReserveAttempt(string attempt, string source) =>
        db.Execute(
            "INSERT INTO output_limits(attempt, source) VALUES(@attempt,@source)",
            new { attempt, source });
}
