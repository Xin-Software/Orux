namespace Orux.Persistence.Sqlite;

[LedgerTable("RecallReceipts")]
internal sealed partial class SqliteUsageStore
{
    public List<DirectUsageProjection> DirectUsage(string run) =>
        db.Query<DirectUsageProjection>(
            """
            SELECT r.id,r.visit,r.sources, (SELECT json_group_array(attempt) FROM
                recall_deliveries WHERE receipt=r.id) AS Requests, (SELECT
                json_group_array(attempt) FROM recall_ambiguities WHERE receipt=r.id) AS
                AmbiguousRequests FROM recall_receipts r WHERE r.run=@run ORDER BY r.id
            """,
            new { run });

    public bool HasRecallReceipts(string root) =>
        db.Scalar<long?>(
            "SELECT 1 FROM recall_receipts WHERE root=@root LIMIT 1",
            new { root }) != null;

    public void RecordRecall(
        string root,
        string? run,
        string? visit,
        string digest,
        string sources) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO recall_receipts(root,run,visit,digest,sources)
            VALUES(@root,@run,@visit,@digest,@sources)
            """,
            new { root, run, visit, digest, sources });
}
