namespace Orux.Persistence.Sqlite;

[LedgerTable("DiscoveryPresented")]
internal sealed partial class SqliteDiscoveryStore
{
    public void RecordSignals(string? run, string item) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO discovery_presented(run, item) VALUES(@run,@item)
            """,
            new { run, item });
}
