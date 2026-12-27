namespace Orux.Persistence.Sqlite;

[LedgerTable("ExecutionCatalog")]
internal sealed partial class SqliteExecutionStore
{
    public string? ReadRecordEnvironments() =>
        db.Scalar<string>("SELECT resources FROM execution_catalog");

    public int RecordEnvironments(string? resources) =>
        db.Execute(
            """
            INSERT OR REPLACE INTO execution_catalog(id, resources) VALUES(1,@resources)
            """,
            new { resources });
}
