namespace Orux.Persistence.Sqlite;

internal sealed class SqliteOpportunityCuesMap(SqliteWriteContext db) : OpportunityCuesMap
{

    public override List<OpportunitiesRow> Opportunities() =>
        db.Query<OpportunitiesRow>(
            """
            SELECT c.origin,c.reason, substr(b.reply,1,160) AS Reply,e.focus
            FROM opportunity_cues c LEFT JOIN brain_inbox b ON b.event=c.reason
            LEFT JOIN focus_episodes e ON e.event=c.origin
            WHERE c.seen=0 ORDER BY c.rowid LIMIT 2
            """);

    public override int InsertRecordOpportunity(string origin) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO opportunity_cues(origin,reason)
            SELECT @origin,'nonzero exit' WHERE NOT EXISTS(
                SELECT 1 FROM discovery_items WHERE origin=@origin AND reason='interest'
                AND state!='discarded')
            """,
            new { origin });

    public override int InsertRecordOpportunityOrigin(string origin) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO opportunity_cues(origin,reason)
            VALUES(@origin,'conversation block')
            """,
            new { origin });

    public override int InsertRecordReviewCue(string origin, string reason) =>
        db.Execute(
            """
            INSERT INTO opportunity_cues(origin,reason) VALUES(@origin,@reason)
            ON CONFLICT(origin) DO UPDATE SET reason=excluded.reason,presented=NULL,seen=0
            """,
            new { origin, reason });

    public override int UpdateOpportunities(string? runId, string origin) =>
        db.Execute(
            "UPDATE opportunity_cues SET presented=@runId WHERE origin=@origin",
            new { runId, origin });

    public override int UpdateRecordOpportunity(string eventId) =>
        db.Execute(
            """
            UPDATE opportunity_cues SET seen=1 WHERE presented IN (
                SELECT run FROM brain_origins WHERE event=@eventId)
            """,
            new { eventId });
}
