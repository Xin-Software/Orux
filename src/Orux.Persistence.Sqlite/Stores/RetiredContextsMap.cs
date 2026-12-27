namespace Orux.Persistence.Sqlite;

[LedgerTable("RetiredContexts")]
internal sealed partial class SqliteContextStore
{
    public int UpdateRetireContexts(string root) =>
        db.Execute(
            """
            WITH RECURSIVE retired(id) AS (
                SELECT @root UNION SELECT child FROM invocations WHERE root=@root
                UNION SELECT c.id FROM contexts c JOIN retired r ON c.parent=r.id
            ) INSERT INTO retired_contexts(id) SELECT id FROM retired
            """,
            new { root });
}
