namespace Orux.Persistence.Sqlite;

internal sealed class InboxMap(SqliteWriteContext db)
{
    internal object? GetEventByRun(string run) =>
        db.Scalar("SELECT event FROM inbox WHERE run=@run", new { run });

    internal object? GetValueByRun(string run) =>
        db.Scalar("SELECT value FROM inbox WHERE run=@run", new { run });

    internal object? ReadReceiveEvent(string id) =>
        db.Scalar(
            """
            SELECT digest FROM inbox WHERE event=@id UNION ALL SELECT digest FROM callbacks
                WHERE event=@id
            """,
            new { id });

    internal int InsertReceiveEvent(string eventArg, string run, string value, string digest) =>
        db.Execute(
            """
            INSERT INTO inbox(event, run, value, digest) VALUES(@eventArg,@run,@value,@digest)
            """,
            new { eventArg, run, value, digest });
}
