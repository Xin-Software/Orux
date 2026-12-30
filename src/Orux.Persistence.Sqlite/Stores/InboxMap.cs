namespace Orux.Persistence.Sqlite;

[LedgerTable("Inbox")]
internal sealed partial class SqliteExternalOperationStore
{
    public string? GetEventByRun(string run) =>
        db.Scalar<string>("SELECT event FROM inbox WHERE run=@run", new { run });

    public string? GetValueByRun(string run) =>
        db.Scalar<string>("SELECT value FROM inbox WHERE run=@run", new { run });

    public string? ReadReceiveEventInbox(string id) =>
        db.Scalar<string>(
            """
            SELECT digest FROM inbox WHERE event=@id UNION ALL SELECT digest FROM callbacks
                WHERE event=@id
            """,
            new { id });

    public void ReceiveEvent(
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
