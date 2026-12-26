namespace Orux.Persistence.Sqlite;

internal sealed class SqliteInboxMap(SqliteWriteContext db) : InboxMap
{
    internal override object? GetEventByRun(string run) =>
        db.Scalar("SELECT event FROM inbox WHERE run=@run", new { run });

    internal override object? GetValueByRun(string run) =>
        db.Scalar("SELECT value FROM inbox WHERE run=@run", new { run });

    internal override object? ReadReceiveEvent(string id) =>
        db.Scalar(
            """
            SELECT digest FROM inbox WHERE event=@id UNION ALL SELECT digest FROM callbacks
                WHERE event=@id
            """,
            new { id });

    internal override int InsertReceiveEvent(
        string eventArg,
        string run,
        string value,
        string digest) =>
        db.Execute(
            """
            INSERT INTO inbox(event, run, value, digest) VALUES(@eventArg,@run,@value,@digest)
            """,
            new { eventArg, run, value, digest });
}
