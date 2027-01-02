namespace Orux.Persistence.Sqlite;

[LedgerTable("DiscoverySignals")]
internal sealed partial class SqliteDiscoveryStore
{
    public bool HasItem(string item) =>
        db.Scalar<long?>("SELECT 1 FROM discovery_signals WHERE item=@item", new { item }) != null;

    public int Signal(
        string item,
        string document,
        long revision,
        string relevance) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO discovery_signals(item, document, revision, relevance)
                VALUES(@item,@document,@revision,@relevance)
            """,
            new { item, document, revision, relevance });
}
