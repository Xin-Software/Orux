namespace Orux.Persistence.Sqlite;

internal sealed class OperationReceiptsMap(SqliteWriteContext db)
{
    internal object? GetReceipt(string run, string visit) =>
        db.Scalar(
            "SELECT body FROM operation_receipts WHERE run=@run AND visit=@visit",
            new { run, visit });

    internal int InsertReceipt(string run, string visit, string body) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO operation_receipts(run, visit, body) VALUES(@run,@visit,@body)
            """,
            new { run, visit, body });
}
