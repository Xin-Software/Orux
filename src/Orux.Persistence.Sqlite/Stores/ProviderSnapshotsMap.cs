namespace Orux.Persistence.Sqlite;

internal sealed class SqliteProviderSnapshotsMap(SqliteWriteContext db) : ProviderSnapshotsMap
{
    internal override long? HasRun(string run) =>
        db.Scalar<long?>("SELECT 1 FROM provider_snapshots WHERE run=@run", new { run });

    internal override int InsertSaveProviderSnapshot(string run) =>
        db.Execute("INSERT INTO provider_snapshots(run) VALUES(@run)", new { run });
}
