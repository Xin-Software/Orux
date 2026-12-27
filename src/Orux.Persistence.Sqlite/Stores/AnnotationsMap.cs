namespace Orux.Persistence.Sqlite;

internal sealed class SqliteAnnotationsMap(SqliteWriteContext db) : AnnotationsMap
{

    public override List<AnnotationsRow> Annotations(string run) =>
        db.Query<AnnotationsRow>(
            """
            SELECT seq,actor,note FROM annotations WHERE run=@run ORDER BY seq LIMIT 32
            """,
            new { run });

    public override object? ReadAnnotate(string run) =>
        db.Scalar("SELECT COALESCE(MAX(seq),0)+1 FROM annotations WHERE run=@run", new { run });

    public override int InsertAnnotate(string run, long seq, string actor, string note) =>
        db.Execute(
            """
            INSERT INTO annotations(run, seq, actor, note) VALUES(@run,@seq,@actor,@note)
            """,
            new { run, seq, actor, note });
}
