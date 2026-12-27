namespace Orux.Persistence.Sqlite;

[LedgerTable("ProviderSnapshots")]
internal sealed partial class SqliteDispatchStore
{
    public bool HasRun(string run) =>
        db.Scalar<long?>("SELECT 1 FROM provider_snapshots WHERE run=@run", new { run }) != null;

    public void StartProviderSnapshot(string run) =>
        db.Execute("INSERT INTO provider_snapshots(run) VALUES(@run)", new { run });
}
