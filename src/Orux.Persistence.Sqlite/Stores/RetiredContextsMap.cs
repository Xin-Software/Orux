namespace Orux.Persistence.Sqlite;

[LedgerTable("RetiredContexts")]
internal sealed partial class SqliteContextStore
{
    public void Retire(string root)
    {
        db.Execute(
            """
            WITH RECURSIVE retired(id) AS (
                SELECT @root UNION SELECT child FROM invocations WHERE root=@root
                UNION SELECT c.id FROM contexts c JOIN retired r ON c.parent=r.id
            ) INSERT INTO retired_contexts(id) SELECT id FROM retired
            """,
            new { root });
        db.Execute(
            """
            UPDATE mutation_receipts SET value='' WHERE run IN retired_contexts;
            DELETE FROM context_values WHERE context IN retired_contexts;
            DELETE FROM reconciled WHERE source IN retired_contexts;
            DELETE FROM contexts WHERE id IN retired_contexts;
            DELETE FROM retired_contexts;
            """);
    }
}
