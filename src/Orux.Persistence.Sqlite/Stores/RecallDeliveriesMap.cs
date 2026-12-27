namespace Orux.Persistence.Sqlite;

[LedgerTable("RecallDeliveries")]
internal sealed partial class SqliteUsageStore
{
    public void RecordDelivery(
        string attempt,
        string root,
        string digest,
        string origin) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO recall_deliveries(attempt, receipt) SELECT @attempt,id FROM
                recall_receipts WHERE root=@root AND digest=@digest AND run=@origin
            """,
            new { attempt, root, digest, origin });
}
