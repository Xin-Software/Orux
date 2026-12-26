namespace Orux.Persistence.Sqlite;

internal sealed class PoliciesMap(SqliteWriteContext db)
{
    internal object? GetRevisionByRun(string runId) =>
        db.Scalar("SELECT revision FROM policies WHERE run=@runId", new { runId });

    internal int InsertRun(string run, string? revision) =>
        db.Execute(
            "INSERT INTO policies(run, revision) VALUES(@run,@revision)",
            new { run, revision });

    internal int UpdateRecordEnvironments(string revision, string previous) =>
        db.Execute(
            """
            UPDATE policies SET revision=@revision WHERE revision=@previous AND run IN (SELECT
                id FROM runs WHERE state IN ('queued','running','resuming','suspended',
                'cancelling') OR state IN ('uncertain','interrupted'))
            """,
            new { revision, previous });
}
