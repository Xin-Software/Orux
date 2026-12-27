namespace Orux.Persistence.Sqlite;

internal sealed class SqlitePreferencesMap(SqliteWriteContext db) : PreferencesMap
{
    public override object? GetWorkflowByOwner(string owner) =>
        db.Scalar("SELECT workflow FROM preferences WHERE owner=@owner", new { owner });

    public override int InsertSetDefault(string owner, string? workflow) =>
        db.Execute(
            """
            INSERT INTO preferences(owner, workflow) VALUES(@owner,@workflow) ON
                CONFLICT(owner) DO UPDATE SET workflow=excluded.workflow
            """,
            new { owner, workflow });
}
