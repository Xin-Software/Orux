namespace Orux.Persistence.Sqlite;

internal sealed class SqliteRetiredContextsMap(SqliteWriteContext db) : RetiredContextsMap
{
    internal override int UpdateRetireContexts(string root) =>
        db.Execute(
            """
            WITH RECURSIVE retired(id) AS (
                SELECT @root UNION SELECT child FROM invocations WHERE root=@root
                UNION SELECT c.id FROM contexts c JOIN retired r ON c.parent=r.id
            ) INSERT INTO retired_contexts(id) SELECT id FROM retired
            """,
            new { root });
}
