namespace Orux.Persistence.Sqlite;

internal sealed class OpportunityCuesMap(SqliteWriteContext db)
{
    internal sealed class OpportunitiesRow
    {
        internal string? Reply { get; init; }
        internal string? Focus { get; init; }
        internal string Origin { get; init; } = null!;
        internal string Reason { get; init; } = null!;
    }

    internal List<OpportunitiesRow> Opportunities() =>
        db.Query<OpportunitiesRow>(
            """
            SELECT c.origin,c.reason, substr(b.reply,1,160) AS Reply,e.focus
            FROM opportunity_cues c LEFT JOIN brain_inbox b ON b.event=c.reason
            LEFT JOIN focus_episodes e ON e.event=c.origin
            WHERE c.seen=0 ORDER BY c.rowid LIMIT 2
            """);

    internal int InsertRecordOpportunity(string origin) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO opportunity_cues(origin,reason)
            SELECT @origin,'nonzero exit' WHERE NOT EXISTS(
                SELECT 1 FROM discovery_items WHERE origin=@origin AND reason='interest'
                AND state!='discarded')
            """,
            new { origin });

    internal int InsertRecordOpportunityOrigin(string origin) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO opportunity_cues(origin,reason)
            VALUES(@origin,'conversation block')
            """,
            new { origin });

    internal int InsertRecordReviewCue(string origin, string reason) =>
        db.Execute(
            """
            INSERT INTO opportunity_cues(origin,reason) VALUES(@origin,@reason)
            ON CONFLICT(origin) DO UPDATE SET reason=excluded.reason,presented=NULL,seen=0
            """,
            new { origin, reason });

    internal int UpdateOpportunities(string? runId, string origin) =>
        db.Execute(
            "UPDATE opportunity_cues SET presented=@runId WHERE origin=@origin",
            new { runId, origin });

    internal int UpdateRecordOpportunity(string eventId) =>
        db.Execute(
            """
            UPDATE opportunity_cues SET seen=1 WHERE presented IN (
                SELECT run FROM brain_origins WHERE event=@eventId)
            """,
            new { eventId });
}
