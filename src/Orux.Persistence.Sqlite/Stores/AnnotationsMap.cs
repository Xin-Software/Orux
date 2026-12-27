namespace Orux.Persistence.Sqlite;

[LedgerTable("Annotations")]
internal sealed partial class SqliteExecutionStore
{
    public List<AnnotationsProjection> Annotations(string run) =>
        db.Query<AnnotationsProjection>(
            """
            SELECT seq,actor,note FROM annotations WHERE run=@run ORDER BY seq LIMIT 32
            """,
            new { run });

    public object? ReadAnnotate(string run) =>
        db.Scalar("SELECT COALESCE(MAX(seq),0)+1 FROM annotations WHERE run=@run", new { run });

    public int InsertAnnotate(string run, long seq, string actor, string note) =>
        db.Execute(
            """
            INSERT INTO annotations(run, seq, actor, note) VALUES(@run,@seq,@actor,@note)
            """,
            new { run, seq, actor, note });
}
