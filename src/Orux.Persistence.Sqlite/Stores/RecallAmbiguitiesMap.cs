namespace Orux.Persistence.Sqlite;

[LedgerTable("RecallAmbiguities")]
internal sealed partial class SqliteUsageStore
{
    public void RecordAmbiguity(string attempt, string root, string digest) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO recall_ambiguities(attempt, receipt) SELECT @attempt,id FROM
                recall_receipts WHERE root=@root AND digest=@digest
            """,
            new { attempt, root, digest });
}
