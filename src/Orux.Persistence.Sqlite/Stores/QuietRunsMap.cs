namespace Orux.Persistence.Sqlite;

internal sealed class QuietRunsMap(SqliteWriteContext db)
{
    internal int DeleteWaitQuestions(string runId) =>
        db.Execute("DELETE FROM quiet_runs WHERE run=@runId", new { runId });

    internal int InsertWaitQuestions(string run) =>
        db.Execute("INSERT OR IGNORE INTO quiet_runs(run) VALUES(@run)", new { run });
}
