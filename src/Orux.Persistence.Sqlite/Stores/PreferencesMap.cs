namespace Orux.Persistence.Sqlite;

[LedgerTable("Preferences")]
internal sealed partial class SqliteSessionStore
{
    public string? GetWorkflowByOwner(string owner) =>
        db.Scalar<string>("SELECT workflow FROM preferences WHERE owner=@owner", new { owner });

    public void SetDefault(string owner, string? workflow) =>
        db.Execute(
            """
            INSERT INTO preferences(owner, workflow) VALUES(@owner,@workflow) ON
                CONFLICT(owner) DO UPDATE SET workflow=excluded.workflow
            """,
            new { owner, workflow });
}
