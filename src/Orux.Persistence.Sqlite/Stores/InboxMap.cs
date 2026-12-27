namespace Orux.Persistence.Sqlite;

internal sealed class SqliteInboxMap(SqliteWriteContext db) : InboxMap
{
    public override object? GetEventByRun(string run) =>
        db.Scalar("SELECT event FROM inbox WHERE run=@run", new { run });

    public override object? GetValueByRun(string run) =>
        db.Scalar("SELECT value FROM inbox WHERE run=@run", new { run });

    public override object? ReadReceiveEvent(string id) =>
        db.Scalar(
            """
            SELECT digest FROM inbox WHERE event=@id UNION ALL SELECT digest FROM callbacks
                WHERE event=@id
            """,
            new { id });

    public override int InsertReceiveEvent(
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
