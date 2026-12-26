namespace Orux.Persistence.Sqlite;

internal sealed class DocumentsMap(SqliteWriteContext db)
{
    internal sealed class DocumentRow
    {
        internal string? Evidence { get; init; }
        internal string? Citations { get; init; }
        internal string Run { get; init; } = null!;
        internal long Revision { get; init; }
        internal string Name { get; init; } = null!;
        internal int Version { get; init; }
        internal string Payload { get; init; } = null!;
        internal string Links { get; init; } = null!;
        internal string Created { get; init; } = null!;
        internal bool Personal { get; init; }
    }

    internal sealed class NextEmbeddingRow
    {
        internal string Id { get; init; } = null!;
        internal long Revision { get; init; }
        internal string Hash { get; init; } = null!;
        internal string Input { get; init; } = null!;
    }

    internal sealed class PendingDiscoveriesRow
    {
        internal string Id { get; init; } = null!;
        internal long Revision { get; init; }
        internal object Content { get; init; } = null!;
    }

    internal List<string> MatchDocuments(string owner, bool personal, string? name, string terms) =>
        db.Query<string>(
            """
            SELECT d.id FROM documents d JOIN document_search s ON s.rowid=d.rowid
            WHERE document_search MATCH @terms AND d.owner=@owner AND d.personal >= @personal
                AND (@name IS NULL OR d.name=@name) ORDER BY rank,d.rowid DESC LIMIT 20
            """,
            new { owner, personal, name, terms });

    internal List<string> MatchDocumentsId(
        string owner,
        bool personal,
        string? name,
        string query) =>
        db.Query<string>(
            """
            SELECT id FROM documents d WHERE  d.owner=@owner AND d.personal >= @personal AND
                (@name IS NULL OR d.name=@name) AND (id=@query OR run=@query OR id IN (SELECT
                id FROM document_exact WHERE value=@query))
            ORDER BY id=@query DESC,rowid DESC LIMIT 20
            """,
            new { owner, personal, name, query });

    internal List<NextEmbeddingRow> NextEmbedding(string owner, string model) =>
        db.Query<NextEmbeddingRow>(
            """
            SELECT e.id,e.revision,e.hash,e.input FROM documents d JOIN document_embeddings e
            ON e.id=d.id AND d.revision=e.revision AND d.hash=e.hash
            WHERE d.owner=@owner AND e.model=@model AND e.vector IS NULL AND e.attempts<3 ORDER
                BY e.attempts,e.rowid LIMIT 1
            """,
            new { owner, model });

    internal List<PendingDiscoveriesRow> PendingDiscoveries(
        string findingType,
        int pageLimit) =>
        db.Query<PendingDiscoveriesRow>(
            """
            WITH current AS (
                SELECT d.rowid AS seq,d.id,d.name,d.revision,v.payload,v.links
                FROM documents d
                JOIN document_versions v USING(id,revision)
                JOIN learned_documents USING(id,revision)
                WHERE d.owner='local' AND d.personal=1
            )
            SELECT id,revision, substr(json_extract(payload,'$.scope'),1,80) AS Content FROM
                current WHERE name=@findingType AND id NOT IN (
                SELECT json_extract(link.value,'$.Id') FROM current k,json_each(k.links) link
                WHERE k.name!=@findingType
            )
            ORDER BY seq DESC LIMIT @pageLimit
            """,
            new { findingType, pageLimit });

    internal long? ReadCheckForecastProcedure(
        string procedureMemory,
        string procedureId,
        long revision,
        string run,
        string profile) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM documents d JOIN document_versions v USING(id,revision)
            JOIN learned_documents l USING(id,revision)
            WHERE d.owner='local' AND d.personal=1 AND d.name=@procedureMemory AND
                d.id=@procedureId AND d.revision=@revision
                AND NOT coalesce(json_extract(v.payload,'$.dormant'),0)
                AND coalesce(json_extract(v.payload,'$.profile'),@profile)=@profile
                AND NOT EXISTS(SELECT 1 FROM memory_challenges WHERE target=@procedureId)
                AND (EXISTS(SELECT 1 FROM memory_presentations
                    WHERE run=@run AND id=@procedureId AND revision=@revision)
                OR EXISTS(SELECT 1 FROM learning_reads WHERE run=@run AND id=@procedureId AND
                revision=@revision))
            """,
            new { procedureMemory, procedureId, revision, run, profile });

    internal object? ReadCurrentDocument(string owner, bool personal, string? name, string id) =>
        db.Scalar(
            """
            SELECT d.revision FROM documents d WHERE  d.owner=@owner AND d.personal >=
                @personal AND (@name IS NULL OR d.name=@name) AND d.id=@id
            """,
            new { owner, personal, name, id });

    internal List<DocumentRow> ReadDocument(string owner, string id, long? revision) =>
        db.Query<DocumentRow>(
            """
            SELECT d.run,d.name,d.personal,v.revision,v.version,v.payload,v.links,
                v.created,l.evidence,c.citations
            FROM documents d JOIN document_versions v ON d.id=v.id
            LEFT JOIN learned_documents l ON l.id=v.id AND l.revision=v.revision
            LEFT JOIN reference_citations c ON c.id=v.id AND c.revision=v.revision
            WHERE d.owner=@owner AND d.id=@id AND v.revision=COALESCE(@revision,d.revision)
            """,
            new { owner, id, revision });

    internal int DeleteForgetDocument(string id) =>
        db.Execute("DELETE FROM documents WHERE id=@id", new { id });

    internal int InsertAddDocument(
        string id,
        string owner,
        string run,
        string name,
        string hash,
        bool personal) =>
        db.Execute(
            """
            INSERT INTO documents(rowid, id, owner, run, name, revision, hash, personal)
                VALUES(NULL,@id,@owner,@run,@name,1,@hash,@personal)
            """,
            new { id, owner, run, name, hash, personal });

    internal int UpdateReviseDocument(string? editId, string hash) =>
        db.Execute(
            """
            UPDATE documents SET revision=revision+1, hash=@hash WHERE id=@editId
            """,
            new { editId, hash });
}
