namespace Orux.Persistence.Sqlite;

internal sealed class RemoteCheckpointsMap(SqliteWriteContext db)
{
    internal object? GetCheckpointByRun(string run) =>
        db.Scalar("SELECT checkpoint FROM remote_checkpoints WHERE run=@run", new { run });

    internal int InsertObserveCheckpoint(string run, string? checkpoint) =>
        db.Execute(
            """
            INSERT INTO remote_checkpoints(run, checkpoint) VALUES(@run,@checkpoint) ON
                CONFLICT(run) DO UPDATE SET checkpoint=excluded.checkpoint
            """,
            new { run, checkpoint });
}
