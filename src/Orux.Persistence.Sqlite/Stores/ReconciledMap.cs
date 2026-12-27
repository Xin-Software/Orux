namespace Orux.Persistence.Sqlite;

[LedgerTable("Reconciled")]
internal sealed partial class SqliteContextStore
{
    public List<MergeContextsProjection> MergeContexts(string source) =>
        db.Query<MergeContextsProjection>(
            """
            SELECT r.destination,r.error FROM reconciled r JOIN contexts c ON r.source=c.id AND
                r.period=c.period WHERE c.id=@source
            """,
            new { source });

    public long? ReadPublishContext(string root) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM reconciled r JOIN contexts c ON c.id=r.source AND c.period=r.period
            WHERE c.id=@root AND r.destination=c.parent AND r.error IS NULL
            """,
            new { root });

    private int RecordMerge(string source, string? error) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO reconciled(source, period, destination, error) SELECT id,
                period,parent,@error FROM contexts WHERE id=@source
            """,
            new { source, error });

    public void Save(ContextMerge merge, string[] sources)
    {
        if (merge.Error == null)
            foreach ((string name, (string Source, long Revision) change) in merge.Changes)
                ApplyRevision(merge.Destination, name, change.Revision);
        foreach (string source in sources)
            RecordMerge(source, merge.Error);
    }
}
