namespace Orux.Persistence.Sqlite;

internal sealed class SqliteDiscoveryPresentedMap(SqliteWriteContext db) : DiscoveryPresentedMap
{
    internal override int InsertDiscoverySignals(string? run, string item) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO discovery_presented(run, item) VALUES(@run,@item)
            """,
            new { run, item });
}
