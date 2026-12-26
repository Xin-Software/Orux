namespace Orux.Persistence.Sqlite;

internal sealed class ExternalFailuresMap(SqliteWriteContext db)
{
    internal object? GetRunByRun(string run) =>
        db.Scalar("SELECT run FROM external_failures WHERE run=@run", new { run });

    internal int InsertExternalFailed(string run) =>
        db.Execute("INSERT OR IGNORE INTO external_failures(run) VALUES(@run)", new { run });
}
