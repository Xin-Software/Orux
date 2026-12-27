using Dapper;
using Microsoft.Data.Sqlite;

namespace Orux.Persistence.Sqlite;

internal sealed class SqliteExecutionCheckpointsMap(SqliteWriteContext db) : ExecutionCheckpointsMap
{
    internal static bool Exists(SqliteConnection connection) =>
        connection.ExecuteScalar<long?>(
            "SELECT 1 FROM sqlite_schema WHERE type='table' AND name='execution_checkpoints'")
        != null;

    public override object? GetBodyByRun(string run) =>
        db.Scalar("SELECT body FROM execution_checkpoints WHERE run=@run", new { run });

    public override int CreateCheckpoint(string run, string body) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO execution_checkpoints(run, revision, body) VALUES (@run,1,
                @body)
            """,
            new { run, body });

    public override int ReplaceCheckpoint(string run, string body, long expected) =>
        db.Execute(
            """
            UPDATE execution_checkpoints SET revision=revision+1,body=@body
            WHERE run=@run AND revision=@expected
            """,
            new { run, body, expected });
}
