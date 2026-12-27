namespace Orux.Persistence.Sqlite;

[LedgerTable("ExecutionCatalog")]
internal sealed partial class SqliteExecutionStore
{
    public object? ReadRecordEnvironments() =>
        db.Scalar("SELECT resources FROM execution_catalog");

    public int InsertRecordEnvironments(string? resources) =>
        db.Execute(
            """
            INSERT OR REPLACE INTO execution_catalog(id, resources) VALUES(1,@resources)
            """,
            new { resources });
}
