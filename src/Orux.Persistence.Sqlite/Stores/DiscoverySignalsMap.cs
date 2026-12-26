namespace Orux.Persistence.Sqlite;

internal sealed class DiscoverySignalsMap(SqliteWriteContext db)
{
    internal sealed class DiscoverySignalsRow
    {
        internal string Item { get; init; } = null!;
        internal string Document { get; init; } = null!;
        internal long Revision { get; init; }
        internal string Relevance { get; init; } = null!;
    }

    internal List<DiscoverySignalsRow> DiscoverySignals() =>
        db.Query<DiscoverySignalsRow>(
            """
            SELECT s.item,s.document,s.revision,s.relevance FROM discovery_signals s
            JOIN documents d ON d.id=s.document AND d.revision=s.revision
            WHERE s.seen IS NULL ORDER BY s.rowid LIMIT 3
            """);

    internal long? HasItem(string item) =>
        db.Scalar<long?>("SELECT 1 FROM discovery_signals WHERE item=@item", new { item });

    internal int InsertSignal(string item, string document, long revision, string relevance) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO discovery_signals(item, document, revision, relevance, seen)
                VALUES(@item,@document,@revision,@relevance,NULL)
            """,
            new { item, document, revision, relevance });

    internal int UpdateOfferExperience(string eventId, string? runId) =>
        db.Execute(
            """
            UPDATE discovery_signals SET seen=@eventId
            WHERE seen IS NULL AND item IN (
                SELECT item FROM discovery_presented WHERE run=@runId)
            """,
            new { eventId, runId });
}
