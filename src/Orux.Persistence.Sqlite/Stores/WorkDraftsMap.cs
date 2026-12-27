namespace Orux.Persistence.Sqlite;

[LedgerTable("WorkDrafts")]
internal sealed partial class SqliteConversationStore
{
    public long? GetExpectedByRun(string? runId) =>
        db.Scalar<long?>("SELECT expected FROM work_drafts WHERE run=@runId", new { runId });

    public void DiscardCheckpointDraft(string? runId) =>
        db.Execute("DELETE FROM work_drafts WHERE run=@runId", new { runId });

    public int DraftCheckpoint(
        string? runId,
        string body,
        string eventId,
        long expected) =>
        db.Execute(
            """
            INSERT INTO work_drafts(run,body,expected,route)
            SELECT run,@body,@expected,CASE WHEN routed THEN focus END
            FROM brain_inbox JOIN focus_pins USING(event)
            WHERE run=@runId AND state='running'
            AND NOT EXISTS(SELECT 1 FROM dialogue_exclusions WHERE event=@eventId)
            ON CONFLICT(run) DO UPDATE SET
                body=excluded.body,expected=excluded.expected,route=excluded.route
            """,
            new { runId, body, eventId, expected });
}
