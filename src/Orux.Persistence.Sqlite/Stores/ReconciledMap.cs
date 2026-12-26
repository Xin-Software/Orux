namespace Orux.Persistence.Sqlite;

internal sealed class SqliteReconciledMap(SqliteWriteContext db) : ReconciledMap
{

    internal override List<MergeContextsRow> MergeContexts(string source) =>
        db.Query<MergeContextsRow>(
            """
            SELECT r.destination,r.error FROM reconciled r JOIN contexts c ON r.source=c.id AND
                r.period=c.period WHERE c.id=@source
            """,
            new { source });

    internal override long? ReadPublishContext(string root) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM reconciled r JOIN contexts c ON c.id=r.source AND c.period=r.period
            WHERE c.id=@root AND r.destination=c.parent AND r.error IS NULL
            """,
            new { root });

    internal override int InsertMergeContexts(string source, string? error) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO reconciled(source, period, destination, error) SELECT id,
                period,parent,@error FROM contexts WHERE id=@source
            """,
            new { source, error });
}
