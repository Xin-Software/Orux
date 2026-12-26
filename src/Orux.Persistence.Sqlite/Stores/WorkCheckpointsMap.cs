namespace Orux.Persistence.Sqlite;

internal sealed class WorkCheckpointsMap(SqliteWriteContext db)
{
    internal sealed class CurrentCheckpointRow
    {
        internal string Event { get; init; } = null!;
        internal string Body { get; init; } = null!;
        internal long Position { get; init; }
    }

    internal List<CurrentCheckpointRow> CurrentCheckpoint(
        string conversationId,
        string? route) =>
        db.Query<CurrentCheckpointRow>(
            """
            WITH latest AS (
                SELECT seq,body FROM work_checkpoints WHERE thread=@conversationId AND route IS
                @route
                ORDER BY seq DESC LIMIT 1
            )
            SELECT d.event,w.body,p.position FROM latest w JOIN dialogue_turns d USING(seq)
            JOIN dialogue_positions p USING(seq)
            JOIN brain_inbox b USING(event) WHERE d.thread=@conversationId AND d.route IS
                @route AND b.state='handled'
            AND NOT EXISTS(SELECT 1 FROM dialogue_exclusions x WHERE x.event=d.event)
            AND NOT EXISTS(SELECT 1 FROM operator_memories m WHERE m.run=b.run AND m.revision>1)
            """,
            new { conversationId, route });

    internal int InsertSaveCheckpoint(string eventId) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO work_checkpoints(seq, thread, route, body) SELECT d.seq,
                d.thread,d.route,w.body FROM dialogue_turns d
            JOIN brain_inbox b USING(event) JOIN work_drafts w USING(run)
            WHERE d.event=@eventId AND w.route IS d.route
            """,
            new { eventId });
}
