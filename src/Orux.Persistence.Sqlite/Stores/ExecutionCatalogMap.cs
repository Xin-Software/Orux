namespace Orux.Persistence.Sqlite;

internal sealed class SqliteExecutionCatalogMap(SqliteWriteContext db) : ExecutionCatalogMap
{
    public override object? ReadRecordEnvironments() =>
        db.Scalar("SELECT resources FROM execution_catalog");

    public override int InsertRecordEnvironments(string? resources) =>
        db.Execute(
            """
            INSERT OR REPLACE INTO execution_catalog(id, resources) VALUES(1,@resources)
            """,
            new { resources });
}
