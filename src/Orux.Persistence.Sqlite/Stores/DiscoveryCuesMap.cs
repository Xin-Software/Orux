namespace Orux.Persistence.Sqlite;

internal sealed class DiscoveryCuesMap(SqliteWriteContext db)
{
    internal sealed class PriorOpportunitiesRow
    {
        internal string? Reply { get; init; }
        internal string? Focus { get; init; }
        internal string Origin { get; init; } = null!;
        internal string Reason { get; init; } = null!;
    }

    internal List<PriorOpportunitiesRow> PriorOpportunities(string id) =>
        db.Query<PriorOpportunitiesRow>(
            """
            SELECT c.origin,c.reason, substr(b.reply,1,160) AS Reply,e.focus
            FROM discovery_cues c LEFT JOIN brain_inbox b ON b.event=c.reason
            LEFT JOIN focus_episodes e ON e.event=c.origin WHERE c.item=@id
            """,
            new { id });

    internal int InsertAttachOpportunities(string item, string run) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO discovery_cues(item,origin,reason)
            SELECT @item,origin,reason FROM opportunity_cues WHERE presented=@run AND seen=0
                AND NOT EXISTS(SELECT 1 FROM discovery_cues WHERE item=@item)
            ORDER BY rowid LIMIT 2
            """,
            new { item, run });
}
