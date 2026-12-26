namespace Orux.Persistence.Sqlite;

internal sealed class RemoteCancellationsMap(SqliteWriteContext db)
{
    internal object? GetRunByRun(string run) =>
        db.Scalar("SELECT run FROM remote_cancellations WHERE run=@run", new { run });

    internal int InsertExternalCancelled(string run) =>
        db.Execute("INSERT OR IGNORE INTO remote_cancellations(run) VALUES(@run)", new { run });
}
