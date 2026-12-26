namespace Orux.Persistence.Sqlite;

internal sealed class SqliteRecallAmbiguitiesMap(SqliteWriteContext db) : RecallAmbiguitiesMap
{
    internal override int InsertTraceRecall(string attempt, string root, string digest) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO recall_ambiguities(attempt, receipt) SELECT @attempt,id FROM
                recall_receipts WHERE root=@root AND digest=@digest
            """,
            new { attempt, root, digest });
}
