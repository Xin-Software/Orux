namespace Orux.Persistence.Sqlite;

internal sealed class ReasonsMap(SqliteWriteContext db)
{
    internal object? GetReasonByRun(string run) =>
        db.Scalar("SELECT reason FROM reasons WHERE run=@run", new { run });

    internal object? ReadGet(string id, string state) =>
        db.Scalar(
            """
            SELECT reason FROM reasons WHERE run=@id
            UNION ALL SELECT 'operating_allowance_exhausted' FROM operating_holds
            WHERE root=@id AND released IS NULL AND @state='queued' LIMIT 1
            """,
            new { id, state });

    internal int InsertCompleteRun(string run) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO reasons(run, reason) VALUES(@run,'workflow_timeout')
            """,
            new { run });

    internal int InsertCompleteRunRun(string run) =>
        db.Execute(
            """
            INSERT OR REPLACE INTO reasons(run, reason) VALUES(@run,'call_output_invalid')
            """,
            new { run });

    internal int InsertRecordRefusal(string run, string reason) =>
        db.Execute(
            "INSERT OR IGNORE INTO reasons(run, reason) VALUES(@run,@reason)",
            new { run, reason });
}
