namespace Orux.Persistence.Sqlite;

internal sealed class SqliteSnapshotProvidersMap(SqliteWriteContext db) : SnapshotProvidersMap
{

    public override List<ProviderSnapshotCurrentRow> ProviderSnapshotCurrent(
        string run) =>
        db.Query<ProviderSnapshotCurrentRow>(
            "SELECT provider,revision FROM snapshot_providers WHERE run=@run",
            new { run });

    public override object? ReadSnapshotPermits(string run, string provider) =>
        db.Scalar(
            """
            SELECT revision FROM snapshot_providers WHERE run=@run AND provider=@provider
            """,
            new { run, provider });

    public override int DeleteInheritProviderSnapshot(string child) =>
        db.Execute("DELETE FROM snapshot_providers WHERE run=@child", new { child });

    public override int InsertInheritProviderSnapshot(string run, string parent) =>
        db.Execute(
            """
            INSERT INTO snapshot_providers(run, provider, revision) SELECT @run,provider,
                revision FROM snapshot_providers WHERE run=@parent
            """,
            new { run, parent });

    public override int InsertSaveProviderSnapshot(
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
