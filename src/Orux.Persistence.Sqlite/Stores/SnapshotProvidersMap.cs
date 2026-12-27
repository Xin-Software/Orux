namespace Orux.Persistence.Sqlite;

[LedgerTable("SnapshotProviders")]
internal sealed partial class SqliteDispatchStore
{
    public List<ProviderSnapshotCurrentProjection> ProviderSnapshotCurrent(
        string run) =>
        db.Query<ProviderSnapshotCurrentProjection>(
            "SELECT provider,revision FROM snapshot_providers WHERE run=@run",
            new { run });

    public object? ReadSnapshotPermits(string run, string provider) =>
        db.Scalar(
            """
            SELECT revision FROM snapshot_providers WHERE run=@run AND provider=@provider
            """,
            new { run, provider });

    public int DeleteInheritProviderSnapshot(string child) =>
        db.Execute("DELETE FROM snapshot_providers WHERE run=@child", new { child });

    public int InsertInheritProviderSnapshot(string run, string parent) =>
        db.Execute(
            """
            INSERT INTO snapshot_providers(run, provider, revision) SELECT @run,provider,
                revision FROM snapshot_providers WHERE run=@parent
            """,
            new { run, parent });

    public int PinSnapshotProvider(
        string run,
        string provider,
        string revision) =>
        db.Execute(
            """
            INSERT INTO snapshot_providers(run, provider, revision) VALUES(@run,@provider,
                @revision)
            """,
            new { run, provider, revision });
}
