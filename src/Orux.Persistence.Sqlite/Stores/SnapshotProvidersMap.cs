namespace Orux.Persistence.Sqlite;

internal sealed class SnapshotProvidersMap(SqliteWriteContext db)
{
    internal sealed class ProviderSnapshotCurrentRow
    {
        internal string Provider { get; init; } = null!;
        internal string Revision { get; init; } = null!;
    }

    internal List<ProviderSnapshotCurrentRow> ProviderSnapshotCurrent(
        string run) =>
        db.Query<ProviderSnapshotCurrentRow>(
            "SELECT provider,revision FROM snapshot_providers WHERE run=@run",
            new { run });

    internal object? ReadSnapshotPermits(string run, string provider) =>
        db.Scalar(
            """
            SELECT revision FROM snapshot_providers WHERE run=@run AND provider=@provider
            """,
            new { run, provider });

    internal int DeleteInheritProviderSnapshot(string child) =>
        db.Execute("DELETE FROM snapshot_providers WHERE run=@child", new { child });

    internal int InsertInheritProviderSnapshot(string run, string parent) =>
        db.Execute(
            """
            INSERT INTO snapshot_providers(run, provider, revision) SELECT @run,provider,
                revision FROM snapshot_providers WHERE run=@parent
            """,
            new { run, parent });

    internal int InsertSaveProviderSnapshot(string run, string provider, string revision) =>
        db.Execute(
            """
            INSERT INTO snapshot_providers(run, provider, revision) VALUES(@run,@provider,
                @revision)
            """,
            new { run, provider, revision });
}
