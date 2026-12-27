namespace Orux.Persistence.Sqlite;

[LedgerTable("ResourceScopes")]
internal sealed partial class SqliteDispatchStore
{
    public string? ReadScope(string run, string block) =>
        db.Scalar<string>(
            "SELECT grants FROM resource_scopes WHERE run=@run AND block=@block",
            new { run, block });

    public void SaveScope(string run, string block, string grants) =>
        db.Execute(
            """
            INSERT OR REPLACE INTO resource_scopes(run, block, grants) VALUES(@run,@block,
                @grants)
            """,
            new { run, block, grants });
}
