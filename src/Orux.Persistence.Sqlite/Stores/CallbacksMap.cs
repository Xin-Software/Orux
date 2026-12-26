namespace Orux.Persistence.Sqlite;

internal sealed class CallbacksMap(SqliteWriteContext db)
{
    internal object? CountRun(string run) =>
        db.Scalar("SELECT count(*) FROM callbacks WHERE run=@run", new { run });

    internal object? ReadWakeExternal(string id) =>
        db.Scalar(
            """
            SELECT digest FROM callbacks WHERE event=@id UNION ALL SELECT digest FROM inbox
                WHERE event=@id
            """,
            new { id });

    internal int InsertWakeExternal(string eventArg, string run, string digest) =>
        db.Execute(
            """
            INSERT INTO callbacks(event, run, digest) VALUES(@eventArg,@run,@digest)
            """,
            new { eventArg, run, digest });
}
