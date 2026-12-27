namespace Orux.Persistence.Sqlite;

[LedgerTable("Callbacks")]
internal sealed partial class SqliteDispatchStore
{
    public long CountRunCallbacks(string run) =>
        db.Scalar<long>("SELECT count(*) FROM callbacks WHERE run=@run", new { run });

    public string? ReadWakeExternal(string id) =>
        db.Scalar<string>(
            """
            SELECT digest FROM callbacks WHERE event=@id UNION ALL SELECT digest FROM inbox
                WHERE event=@id
            """,
            new { id });

    public void WakeExternal(string eventArg, string run, string digest) =>
        db.Execute(
            """
            INSERT INTO callbacks(event, run, digest) VALUES(@eventArg,@run,@digest)
            """,
            new { eventArg, run, digest });
}
