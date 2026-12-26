namespace Orux.Persistence.Sqlite;

internal sealed class DiscoveryPresentedMap(SqliteWriteContext db)
{
    internal int InsertDiscoverySignals(string? run, string item) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO discovery_presented(run, item) VALUES(@run,@item)
            """,
            new { run, item });
}
