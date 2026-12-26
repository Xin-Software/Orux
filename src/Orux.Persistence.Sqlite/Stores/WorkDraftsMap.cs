namespace Orux.Persistence.Sqlite;

internal sealed class SqliteWorkDraftsMap(SqliteWriteContext db) : WorkDraftsMap
{
    internal override object? GetExpectedByRun(string? runId) =>
        db.Scalar("SELECT expected FROM work_drafts WHERE run=@runId", new { runId });

    internal override int DeleteCommitCheckpoint(string? runId) =>
        db.Execute("DELETE FROM work_drafts WHERE run=@runId", new { runId });

    internal override int InsertDraftCheckpoint(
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
