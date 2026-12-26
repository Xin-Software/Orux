namespace Orux.Persistence.Sqlite;

internal sealed class SqliteGrantRunsMap(SqliteWriteContext db) : GrantRunsMap
{
    internal override object? ReadRunGrantCurrent(string run) =>
        db.Scalar(
            """
            SELECT grant_id FROM grant_runs
            WHERE run=coalesce((SELECT root FROM invocations WHERE child=@run),@run)
            """,
            new { run });

    internal override int InsertAdmitCalls(string run, string parent) =>
        db.Execute(
            """
            INSERT INTO grant_runs(run, grant_id) SELECT @run,grant_id FROM grant_runs WHERE
                run=@parent
            """,
            new { run, parent });

    internal override int InsertBindGrant(string run, string grantId) =>
        db.Execute(
            "INSERT INTO grant_runs(run, grant_id) VALUES(@run,@grantId)",
            new { run, grantId });
}
