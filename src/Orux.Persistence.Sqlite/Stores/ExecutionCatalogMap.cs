namespace Orux.Persistence.Sqlite;

internal sealed class ExecutionCatalogMap(SqliteWriteContext db)
{
    internal object? ReadRecordEnvironments() =>
        db.Scalar("SELECT resources FROM execution_catalog");

    internal int InsertRecordEnvironments(string? resources) =>
        db.Execute(
            """
            INSERT OR REPLACE INTO execution_catalog(id, resources) VALUES(1,@resources)
            """,
            new { resources });
}
