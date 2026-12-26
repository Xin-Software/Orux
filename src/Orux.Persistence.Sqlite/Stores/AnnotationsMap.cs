namespace Orux.Persistence.Sqlite;

internal sealed class AnnotationsMap(SqliteWriteContext db)
{
    internal sealed class AnnotationsRow
    {
        internal long Seq { get; init; }
        internal string Actor { get; init; } = null!;
        internal string Note { get; init; } = null!;
    }

    internal List<AnnotationsRow> Annotations(string run) =>
        db.Query<AnnotationsRow>(
            """
            SELECT seq,actor,note FROM annotations WHERE run=@run ORDER BY seq LIMIT 32
            """,
            new { run });

    internal object? ReadAnnotate(string run) =>
        db.Scalar("SELECT COALESCE(MAX(seq),0)+1 FROM annotations WHERE run=@run", new { run });

    internal int InsertAnnotate(string run, long seq, string actor, string note) =>
        db.Execute(
            """
            INSERT INTO annotations(run, seq, actor, note) VALUES(@run,@seq,@actor,@note)
            """,
            new { run, seq, actor, note });
}
