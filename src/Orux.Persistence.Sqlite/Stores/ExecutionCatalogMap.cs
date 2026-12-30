namespace Orux.Persistence.Sqlite;

[LedgerTable("ExecutionCatalog")]
internal sealed partial class SqliteExternalOperationStore
{
    public string? ReadRecordEnvironments() =>
        db.Scalar<string>("SELECT resources FROM execution_catalog");

    public int RecordEnvironments(string? resources) =>
        db.Execute(
            """
            INSERT OR REPLACE INTO execution_catalog(id, resources) VALUES(1,@resources)
            """,
            new { resources });
    public void RecordEnvironmentChanges(string revision, string previous) =>
        db.Execute(
            """
            UPDATE runs SET policy_revision=@revision WHERE policy_revision=@previous
            AND state IN ('queued','running','resuming','suspended','cancelling',
                'uncertain','interrupted')
            """,
            new { revision, previous });
}
