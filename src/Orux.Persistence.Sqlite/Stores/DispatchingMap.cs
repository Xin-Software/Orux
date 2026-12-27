namespace Orux.Persistence.Sqlite;

[LedgerTable("Dispatching")]
internal sealed partial class SqliteExecutionStore
{
    public int DeleteRelease(string run) =>
        db.Execute("DELETE FROM dispatching WHERE run=@run", new { run });

    public int InsertClaim(string run) =>
        db.Execute("INSERT INTO dispatching(run) VALUES(@run)", new { run });
}
