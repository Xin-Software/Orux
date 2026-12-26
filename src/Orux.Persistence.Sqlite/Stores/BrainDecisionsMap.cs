namespace Orux.Persistence.Sqlite;

internal sealed class BrainDecisionsMap(SqliteWriteContext db)
{
    internal object? GetDecisionByRun(string? runId) =>
        db.Scalar("SELECT decision FROM brain_decisions WHERE run=@runId", new { runId });

    internal long? ReadRejectBrainEvent(string id) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM brain_decisions JOIN brain_inbox USING(run) WHERE event=@id
            """,
            new { id });

    internal int DeleteCommitDisposition(string runId) =>
        db.Execute("DELETE FROM brain_decisions WHERE run=@runId", new { runId });

    internal int InsertSaveDecision(string eventId, string? runId, string decision) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO brain_decisions(run, decision) SELECT run,@decision FROM
                brain_inbox WHERE event=@eventId AND run=@runId AND state='running'
            """,
            new { eventId, runId, decision });
}
