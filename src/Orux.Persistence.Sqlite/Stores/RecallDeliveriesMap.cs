namespace Orux.Persistence.Sqlite;

internal sealed class SqliteRecallDeliveriesMap(SqliteWriteContext db) : RecallDeliveriesMap
{
    internal override int InsertTraceRecall(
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
