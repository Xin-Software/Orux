namespace Orux.Persistence.Sqlite;

[LedgerTable("OperatingHolds")]
internal sealed partial class SqliteUsageStore
{
    public bool HasOperatingHolds() =>
        db.Scalar<long?>("SELECT 1 FROM operating_holds WHERE released IS NULL LIMIT 1") != null;

    public long ReadHeldWork() =>
        db.Scalar<long>(
            """
            SELECT count(*) FROM operating_holds h JOIN runs r ON r.id=h.root
            WHERE released IS NULL AND r.state='queued'
            """);

    public void HoldObjective(string root) =>
        db.Execute("INSERT INTO operating_holds(root) VALUES(@root)", new { root });

    public void HoldExecution(string root) =>
        db.Execute("INSERT OR IGNORE INTO operating_holds(root) VALUES(@root)", new { root });

    public void ReleaseExecution(string runId, string released) =>
        db.Execute(
            """
            UPDATE operating_holds SET released=@released WHERE root=@runId AND released IS NULL
            """,
            new { runId, released });
}
