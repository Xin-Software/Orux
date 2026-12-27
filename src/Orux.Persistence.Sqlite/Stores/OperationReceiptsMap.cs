namespace Orux.Persistence.Sqlite;

[LedgerTable("OperationReceipts")]
internal sealed partial class SqliteCheckpointStore
{
    public string? GetReceipt(string run, string visit) =>
        db.Scalar<string>(
            "SELECT body FROM operation_receipts WHERE run=@run AND visit=@visit",
            new { run, visit });

    public bool TryRecordReceipt(string run, string visit, string body) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO operation_receipts(run, visit, body) VALUES(@run,@visit,@body)
            """,
            new { run, visit, body }) == 1;
}
