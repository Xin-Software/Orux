namespace Orux.Persistence.Sqlite;

internal sealed class SqliteResourceScopesMap(SqliteWriteContext db) : ResourceScopesMap
{
    internal override object? ReadScope(string run, string block) =>
        db.Scalar(
            "SELECT grants FROM resource_scopes WHERE run=@run AND block=@block",
            new { run, block });

    internal override int InsertSaveScope(string run, string block, string grants) =>
        db.Execute(
            """
            INSERT OR REPLACE INTO resource_scopes(run, block, grants) VALUES(@run,@block,
                @grants)
            """,
            new { run, block, grants });
}
