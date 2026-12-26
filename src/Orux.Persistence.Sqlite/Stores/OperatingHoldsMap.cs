namespace Orux.Persistence.Sqlite;

internal sealed class SqliteOperatingHoldsMap(SqliteWriteContext db) : OperatingHoldsMap
{
    internal override long? ReadClaim() =>
        db.Scalar<long?>("SELECT 1 FROM operating_holds WHERE released IS NULL LIMIT 1");

    internal override object? ReadHeldWork() =>
        db.Scalar(
            """
            SELECT count(*) FROM operating_holds h JOIN runs r ON r.id=h.root
            WHERE released IS NULL AND r.state='queued'
            """);

    internal override int InsertQueueObjective(string root) =>
        db.Execute("INSERT INTO operating_holds(root) VALUES(@root)", new { root });

    internal override int InsertReleaseExecution(string root) =>
        db.Execute("INSERT OR IGNORE INTO operating_holds(root) VALUES(@root)", new { root });

    internal override int UpdateReleaseExecution(string runId, string released) =>
        db.Execute(
            """
            UPDATE operating_holds SET released=@released WHERE root=@runId AND released IS NULL
            """,
            new { runId, released });
}
