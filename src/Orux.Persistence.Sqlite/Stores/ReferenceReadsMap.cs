namespace Orux.Persistence.Sqlite;

internal sealed class ReferenceReadsMap(SqliteWriteContext db)
{
    internal sealed class CitationRow
    {
        internal string Id { get; init; } = null!;
        internal long Revision { get; init; }
        internal int Version { get; init; }
        internal string Retrieved { get; init; } = null!;
    }

    internal object? CountRun(string run) =>
        db.Scalar("SELECT count(*) FROM reference_reads WHERE run=@run", new { run });

    internal List<CitationRow> ReadCitation(string root, string reference) =>
        db.Query<CitationRow>(
            """
            SELECT d.id,d.revision,v.version,rr.retrieved FROM reference_reads rr
            JOIN approved_references a USING(id,revision)
            JOIN documents d USING(id,revision)
            JOIN document_versions v USING(id,revision)
            WHERE rr.root=@root AND rr.released=1 AND d.owner='local' AND d.personal=0
            AND 'ref/'||d.id||'/'||d.revision=@reference ORDER BY rr.retrieved DESC,rr.run
                LIMIT 1
            """,
            new { root, reference });

    internal int InsertRegisterRead(
        string run,
        string root,
        string sourceId,
        long revision,
        string retrieved) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO reference_reads(run, root, id, revision, retrieved, released)
                VALUES(@run,@root,@sourceId,@revision,@retrieved,0)
            """,
            new { run, root, sourceId, revision, retrieved });

    internal int UpdateResearch(string run) =>
        db.Execute("UPDATE reference_reads SET released=1 WHERE run=@run", new { run });
}
