namespace Orux.Persistence.Sqlite;

internal sealed class DiscoveryRunsMap(SqliteWriteContext db)
{
    internal object? ReadAdmitOperating(string root) =>
        db.Scalar(
            """
            SELECT coalesce(
                (SELECT 'discovery:'||item FROM discovery_runs WHERE run=@root),
                (SELECT 'event:'||event FROM brain_origins WHERE run=@root))
            """,
            new { root });
}
