namespace Orux.Persistence.Sqlite;

internal sealed class RecallReceiptsMap(SqliteWriteContext db)
{
    internal sealed class DirectUsageRow
    {
        internal long Id { get; init; }
        internal string Visit { get; init; } = null!;
        internal string Sources { get; init; } = null!;
        internal string Requests { get; init; } = null!;
        internal string AmbiguousRequests { get; init; } = null!;
    }

    internal List<DirectUsageRow> DirectUsage(string run) =>
        db.Query<DirectUsageRow>(
            """
            SELECT r.id,r.visit,r.sources, (SELECT json_group_array(attempt) FROM
                recall_deliveries WHERE receipt=r.id) AS Requests, (SELECT
                json_group_array(attempt) FROM recall_ambiguities WHERE receipt=r.id) AS
                AmbiguousRequests FROM recall_receipts r WHERE r.run=@run ORDER BY r.id
            """,
            new { run });

    internal long? ReadTraceRecall(string root) =>
        db.Scalar<long?>("SELECT 1 FROM recall_receipts WHERE root=@root LIMIT 1", new { root });

    internal int InsertRecordRecall(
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
