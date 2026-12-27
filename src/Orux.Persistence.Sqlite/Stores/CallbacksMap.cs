namespace Orux.Persistence.Sqlite;

[LedgerTable("Callbacks")]
internal sealed partial class SqliteDispatchStore
{
    public object? CountRunCallbacks(string run) =>
        db.Scalar("SELECT count(*) FROM callbacks WHERE run=@run", new { run });

    public object? ReadWakeExternal(string id) =>
        db.Scalar(
            """
            SELECT digest FROM callbacks WHERE event=@id UNION ALL SELECT digest FROM inbox
                WHERE event=@id
            """,
            new { id });

    public int InsertWakeExternal(string eventArg, string run, string digest) =>
        db.Execute(
            """
            INSERT INTO callbacks(event, run, digest) VALUES(@eventArg,@run,@digest)
            """,
            new { eventArg, run, digest });
}
