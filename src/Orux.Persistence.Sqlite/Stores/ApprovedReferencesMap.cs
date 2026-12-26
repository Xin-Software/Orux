namespace Orux.Persistence.Sqlite;

internal sealed class ApprovedReferencesMap(SqliteWriteContext db)
{
    internal sealed class ResearchSourcesRow
    {
        internal string Id { get; init; } = null!;
        internal long Revision { get; init; }
        internal int Version { get; init; }
        internal string Retrieved { get; init; } = null!;
    }

    internal sealed class ExploreRow
    {
        internal string Id { get; init; } = null!;
        internal long Revision { get; init; }
        internal int Version { get; init; }
        internal string Excerpt { get; init; } = null!;
        internal bool Truncated { get; init; }
    }

    internal sealed class ReferencesRow
    {
        internal string Id { get; init; } = null!;
        internal long Revision { get; init; }
    }

    internal long Count() =>
        db.Scalar<long>("SELECT count(*) FROM approved_references");

    internal List<ExploreRow> Explore(
        string terms,
        int offset,
        string marker) =>
        db.Query<ExploreRow>(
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

    internal long? ReadResearch() =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM approved_references a JOIN documents d USING(id,revision)
            JOIN document_versions v USING(id,revision) WHERE d.owner='local' AND d.personal=0
                LIMIT 1
            """);

    internal List<ReferencesRow> References() =>
        db.Query<ReferencesRow>(
            """
            SELECT d.id,d.revision FROM approved_references a JOIN documents d USING(id,
                revision)
            JOIN document_versions v USING(id,revision) WHERE d.owner='local' AND d.personal=0
                ORDER BY d.id
            """);

    internal List<ResearchSourcesRow> ResearchSources(
        string run,
        string root) =>
        db.Query<ResearchSourcesRow>(
            """
            SELECT d.id,d.revision,v.version,rr.retrieved FROM approved_references a JOIN
                documents d USING(id,revision)
            JOIN document_versions v USING(id,revision) JOIN reference_reads rr USING(id,
                revision) WHERE d.owner='local' AND d.personal=0 AND rr.run=@run AND
                rr.root=@root ORDER BY d.id LIMIT 4
            """,
            new { run, root });

    internal int DeleteApproveReference(string id, long revision) =>
        db.Execute(
            "DELETE FROM approved_references WHERE id=@id AND revision=@revision",
            new { id, revision });

    internal int DeleteCheckCollectionSize() =>
        db.Execute(
            """
            DELETE FROM approved_references WHERE NOT EXISTS (
                SELECT 1 FROM documents d WHERE d.id=approved_references.id
                AND d.revision=approved_references.revision)
            """);

    internal int InsertApproveReference(string id, long revision) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO approved_references(id, revision) VALUES(@id,@revision)
            """,
            new { id, revision });
}
