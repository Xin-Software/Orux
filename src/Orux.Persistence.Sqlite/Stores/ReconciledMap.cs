namespace Orux.Persistence.Sqlite;

internal sealed class ReconciledMap(SqliteWriteContext db)
{
    internal sealed class MergeContextsRow
    {
        internal string? Error { get; init; }
        internal string Destination { get; init; } = null!;
    }

    internal List<MergeContextsRow> MergeContexts(string source) =>
        db.Query<MergeContextsRow>(
            """
            SELECT r.destination,r.error FROM reconciled r JOIN contexts c ON r.source=c.id AND
                r.period=c.period WHERE c.id=@source
            """,
            new { source });

    internal long? ReadPublishContext(string root) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM reconciled r JOIN contexts c ON c.id=r.source AND c.period=r.period
            WHERE c.id=@root AND r.destination=c.parent AND r.error IS NULL
            """,
            new { root });

    internal int InsertMergeContexts(string source, string? error) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO reconciled(source, period, destination, error) SELECT id,
                period,parent,@error FROM contexts WHERE id=@source
            """,
            new { source, error });
}
