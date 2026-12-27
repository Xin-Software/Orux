namespace Orux.Persistence.Sqlite;

[LedgerTable("ApprovedReferences")]
internal sealed partial class SqliteDocumentStore
{
    public long Count() =>
        db.Scalar<long>("SELECT count(*) FROM approved_references");

    public List<ExploreProjection> Explore(
        string terms,
        int offset,
        string marker) =>
        db.Query<ExploreProjection>(
            """
            SELECT d.id,d.revision,v.version, CASE WHEN length(v.payload)<=768 THEN v.payload
                    ELSE substr(content,max(1,instr(highlight(document_search,0,@marker,''),
                @marker)-240),
                                768) END AS Excerpt, length(v.payload)>768 AS Truncated FROM
                approved_references a JOIN documents d USING(id,revision)
            JOIN document_versions v USING(id,revision) JOIN document_search ON
                document_search.rowid=d.rowid WHERE d.owner='local' AND d.personal=0 AND
                document_search MATCH @terms ORDER BY rank,d.id LIMIT 4 OFFSET @offset
            """,
            new { terms, offset, marker });

    public bool HasApprovedReferences() =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM approved_references a JOIN documents d USING(id,revision)
            JOIN document_versions v USING(id,revision) WHERE d.owner='local' AND d.personal=0
                LIMIT 1
            """) != null;

    public List<ReferencesProjection> References() =>
        db.Query<ReferencesProjection>(
            """
            SELECT d.id,d.revision FROM approved_references a JOIN documents d USING(id,
                revision)
            JOIN document_versions v USING(id,revision) WHERE d.owner='local' AND d.personal=0
                ORDER BY d.id
            """);

    public List<ResearchSourcesProjection> ResearchSources(
        string run,
        string root) =>
        db.Query<ResearchSourcesProjection>(
            """
            SELECT d.id,d.revision,v.version,rr.retrieved FROM approved_references a JOIN
                documents d USING(id,revision)
            JOIN document_versions v USING(id,revision) JOIN reference_reads rr USING(id,
                revision) WHERE d.owner='local' AND d.personal=0 AND rr.run=@run AND
                rr.root=@root ORDER BY d.id LIMIT 4
            """,
            new { run, root });

    public void RevokeReference(string id, long revision) =>
        db.Execute(
            "DELETE FROM approved_references WHERE id=@id AND revision=@revision",
            new { id, revision });

    public void PurgeObsoleteApprovals() =>
        db.Execute(
            """
            DELETE FROM approved_references WHERE NOT EXISTS (
                SELECT 1 FROM documents d WHERE d.id=approved_references.id
                AND d.revision=approved_references.revision)
            """);

    public void ApproveReference(string id, long revision) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO approved_references(id, revision) VALUES(@id,@revision)
            """,
            new { id, revision });
}
