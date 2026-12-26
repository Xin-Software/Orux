namespace Orux.Persistence.Sqlite;

internal sealed class SqliteDiscoverySignalsMap(SqliteWriteContext db) : DiscoverySignalsMap
{

    internal override List<DiscoverySignalsRow> DiscoverySignals() =>
        db.Query<DiscoverySignalsRow>(
            """
            SELECT s.item,s.document,s.revision,s.relevance FROM discovery_signals s
            JOIN documents d ON d.id=s.document AND d.revision=s.revision
            WHERE s.seen IS NULL ORDER BY s.rowid LIMIT 3
            """);

    internal override long? HasItem(string item) =>
        db.Scalar<long?>("SELECT 1 FROM discovery_signals WHERE item=@item", new { item });

    internal override int InsertSignal(
        string item,
        string document,
        long revision,
        string relevance) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO discovery_signals(item, document, revision, relevance, seen)
                VALUES(@item,@document,@revision,@relevance,NULL)
            """,
            new { item, document, revision, relevance });

    internal override int UpdateOfferExperience(string eventId, string? runId) =>
        db.Execute(
            """
            UPDATE discovery_signals SET seen=@eventId
            WHERE seen IS NULL AND item IN (
                SELECT item FROM discovery_presented WHERE run=@runId)
            """,
            new { eventId, runId });
}
