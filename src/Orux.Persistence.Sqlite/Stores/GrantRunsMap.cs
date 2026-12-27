namespace Orux.Persistence.Sqlite;

[LedgerTable("GrantRuns")]
internal sealed partial class SqliteGrantStore
{
    public string? GrantForRun(string run) =>
        db.Scalar<string>(
            """
            SELECT grant_id FROM grant_runs
            WHERE run=coalesce((SELECT root FROM invocations WHERE child=@run),@run)
            """,
            new { run });

    public void InheritRunGrant(string run, string parent) =>
        db.Execute(
            """
            INSERT INTO grant_runs(run, grant_id) SELECT @run,grant_id FROM grant_runs WHERE
                run=@parent
            """,
            new { run, parent });

    public void BindRun(string run, string grantId) =>
        db.Execute(
            "INSERT INTO grant_runs(run, grant_id) VALUES(@run,@grantId)",
            new { run, grantId });
}
