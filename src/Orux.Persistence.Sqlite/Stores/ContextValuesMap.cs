namespace Orux.Persistence.Sqlite;

[LedgerTable("ContextValues")]
internal sealed partial class SqliteContextStore
{
    public List<CollectChangesProjection> CollectChanges(
        string source,
        string destination) =>
        db.Query<CollectChangesProjection>(
            """
            SELECT v.name,v.current, v.baseline IS d.current AS Matches, CASE WHEN v.baseline
                IS
                NULL THEN r.schema_text END AS NewSchema FROM context_values v JOIN revisions r
                ON r.id=v.current
            LEFT JOIN context_values d ON d.context=@destination AND d.name=v.name
            WHERE v.context=@source AND v.baseline IS NOT v.current ORDER BY v.name
            """,
            new { source, destination });

    public object? ReadContext(string context, string name) =>
        db.Scalar(
            """
            SELECT value FROM context_values JOIN revisions ON current=id WHERE
                context=@context AND name=@name
            """,
            new { context, name });

    public object? ReadDeclare(string run, string? vKey) =>
        db.Scalar(
            """
            SELECT schema_text FROM context_values JOIN revisions ON current=id WHERE
                context=@run AND name=@vKey
            """,
            new { run, vKey });

    public int DeleteDerive(string id) =>
        db.Execute("DELETE FROM context_values WHERE context=@id", new { id });

    public int InsertDeriveContextValues(string context, string parent) =>
        db.Execute(
            """
            INSERT INTO context_values(context, name, baseline, current) SELECT @context,name,
                current,current FROM context_values WHERE context=@parent
            """,
            new { context, parent });

    private int ApplyRevision(string context, string name, long current) =>
        db.Execute(
            """
            INSERT INTO context_values(context,name,current) VALUES(@context,@name,@current)
            ON CONFLICT(context,name) DO UPDATE SET current=excluded.current
            """,
            new { context, name, current });

    public int WriteContextValue(string context, string name) =>
        db.Execute(
            """
            INSERT INTO context_values(context,name,current) VALUES(@context,@name,
                last_insert_rowid())
            ON CONFLICT(context,name) DO UPDATE SET current=excluded.current
            """,
            new { context, name });
}
