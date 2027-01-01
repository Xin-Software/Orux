namespace Orux.Persistence.Sqlite;

[LedgerTable("DiscoveryMembers")]
internal sealed partial class SqliteDiscoveryStore
{
    public long? WindowBoundary(string? run) =>
        db.Scalar<long?>(
            """
            SELECT revision FROM discovery_items WHERE run=@run AND state='running'
                AND reason='experience' AND reference GLOB 'window:*'
            """,
            new { run });

    public string? ExperienceEvent(long seq) =>
        db.Scalar<string>("SELECT event FROM dialogue_turns WHERE seq=@seq", new { seq });

    public long? ExperienceSequence(string eventId) =>
        db.Scalar<long?>(
            "SELECT seq FROM dialogue_turns WHERE event=@eventId",
            new { eventId });

    public bool DeliveredExperience(string? run, string eventId) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM discovery_items i JOIN recall_receipts r ON r.root=i.run
            JOIN recall_deliveries l ON l.receipt=r.id JOIN json_each(r.sources) s
            JOIN dialogue_turns d ON d.event=json_extract(s.value,'$.EventId')
            JOIN brain_inbox b ON b.event=d.event AND b.run=json_extract(s.value,'$.RunId')
            WHERE i.run=@run AND i.state='running' AND i.reason='experience'
                AND i.reference GLOB 'window:*' AND d.seq<=i.revision
                AND d.event=@eventId AND d.route IS NULL AND instr(d.event,' ')=0
                AND b.state='handled' AND b.reply IS NOT NULL
                AND NOT EXISTS(SELECT 1 FROM dialogue_exclusions x WHERE x.event=d.event)
                AND NOT EXISTS(SELECT 1 FROM operator_memories o WHERE o.run=b.run
                    AND o.revision>1)
            LIMIT 1
            """,
            new { run, eventId }) != null;

    public bool WindowDue(long cutoff) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM dialogue_turns d JOIN brain_inbox b USING(event)
            WHERE d.seq>coalesce((SELECT max(revision) FROM discovery_items
                WHERE reason='experience' AND reference GLOB 'window:*'),0)
              AND d.route IS NULL AND instr(d.event,' ')=0 AND b.state='handled'
              AND b.run IS NOT NULL AND b.reply IS NOT NULL AND unixepoch(b.created)<=@cutoff
              AND NOT EXISTS(SELECT 1 FROM dialogue_exclusions x WHERE x.event=d.event)
              AND NOT EXISTS(SELECT 1 FROM operator_memories o WHERE o.run=b.run
                  AND o.revision>1)
            LIMIT 1
            """,
            new { cutoff }) != null;

    private static string Searches(bool empty)
    {
        if (!Orux.Application.Exploration.DiscoveryEvents.Navigation)
            return "";
        string condition = empty ? " AND a.matches=0" : "";
        return " + (SELECT count(*) FROM graph_access a WHERE a.run=b.run " +
            $"AND a.method='search_memory'{condition})";
    }

    public List<ExperienceProjection> WindowMembers(string? item, int limit) =>
        db.Query<ExperienceProjection>(
            $"""
            SELECT d.seq,d.event,d.thread,b.run,b.message,b.reply,
                CASE WHEN @item IS NULL THEN '[]' ELSE (
                    SELECT json_group_array(json_object('name',c.tool,'status',c.status,
                        'result',json(c.result)) ORDER BY c.rowid)
                    FROM local_calls c WHERE c.run=b.run) END AS Tools
                ,(SELECT count(*) FROM recall_receipts r WHERE r.root=b.run)
                    {Searches(false)} AS Searches
                ,(SELECT count(*) FROM recall_receipts r WHERE r.root=b.run
                    AND json_array_length(r.sources)=0){Searches(true)} AS EmptySearches
            FROM dialogue_turns d JOIN brain_inbox b USING(event)
            WHERE d.seq > CASE WHEN @item IS NULL THEN coalesce((
                SELECT max(revision) FROM discovery_items
                WHERE reason='experience' AND reference GLOB 'window:*'),0) ELSE 0 END
                AND (@item IS NULL OR d.seq IN (
                    SELECT j.value FROM discovery_items i
                    JOIN json_each(CASE WHEN i.reference GLOB 'window:*'
                        THEN substr(i.reference,8) ELSE '[]' END) j
                    WHERE i.id=@item AND i.state='running' AND i.reason='experience'))
                AND d.route IS NULL AND instr(d.event,' ')=0 AND b.state='handled'
                AND b.reply IS NOT NULL AND b.run IS NOT NULL
                AND NOT EXISTS(SELECT 1 FROM dialogue_exclusions x WHERE x.event=d.event)
                AND NOT EXISTS(SELECT 1 FROM operator_memories o WHERE o.run=b.run
                    AND o.revision>1)
            ORDER BY d.seq LIMIT @limit
            """,
            new { item, limit });

    public List<DiscoveryMembersDiscoveryViewProjection> DiscoveryViewDiscoveryMembers(
        string sourceId,
        string origin) =>
        db.Query<DiscoveryMembersDiscoveryViewProjection>(
            """
            SELECT b.event,b.run, substr(message,1,256) AS Message, substr(reply,1,256) AS
                Reply FROM discovery_members m JOIN brain_inbox b USING(event)
            WHERE m.item=@sourceId AND m.event!=@origin ORDER BY m.rowid LIMIT 3
            """,
            new { sourceId, origin });

    public bool HasEvent(string origin) =>
        db.Scalar<long?>(
            "SELECT 1 FROM discovery_members WHERE event=@origin",
            new { origin }) != null;

    public bool IsMember(string item, string eventId) =>
        db.Scalar<long?>(
            "SELECT 1 FROM discovery_members WHERE item=@item AND event=@eventId",
            new { item, eventId }) != null;

    public void QueueEpisode(string eventArg, string item) =>
        db.Execute(
            "INSERT INTO discovery_members(event, item) VALUES(@eventArg,@item)",
            new { eventArg, item });
}
