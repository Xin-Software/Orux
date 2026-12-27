using Dapper;
using Microsoft.Data.Sqlite;

namespace Orux.Persistence.Sqlite;

[LedgerTable("ExecutionCheckpoints")]
internal sealed partial class SqliteCheckpointStore
{
    internal static bool Exists(SqliteConnection connection) =>
        connection.ExecuteScalar<long?>(
            "SELECT 1 FROM sqlite_schema WHERE type='table' AND name='execution_checkpoints'")
        != null;

    public string? GetBodyByRun(string run) =>
        db.Scalar<string>("SELECT body FROM execution_checkpoints WHERE run=@run", new { run });

    private int CreateCheckpoint(string run, string body) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO execution_checkpoints(run, revision, body) VALUES (@run,1,
                @body)
            """,
            new { run, body });

    private int ReplaceCheckpoint(string run, string body, long expected) =>
        db.Execute(
            """
            UPDATE execution_checkpoints SET revision=revision+1,body=@body
            WHERE run=@run AND revision=@expected
            """,
            new { run, body, expected });

    public bool Save(WorkflowCheckpoint checkpoint) =>
        checkpoint.IsInitial
            ? CreateCheckpoint(checkpoint.Run, checkpoint.Body) == 1
            : ReplaceCheckpoint(checkpoint.Run, checkpoint.Body, checkpoint.Expected) == 1;
}
