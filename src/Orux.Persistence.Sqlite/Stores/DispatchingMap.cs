namespace Orux.Persistence.Sqlite;

[LedgerTable("Dispatching")]
internal sealed partial class SqliteRunMetadataStore
{
    public void ReleaseDispatch(string run) =>
        db.Execute("DELETE FROM dispatching WHERE run=@run", new { run });

    public void ClaimDispatch(string run) =>
        db.Execute("INSERT INTO dispatching(run) VALUES(@run)", new { run });
}
