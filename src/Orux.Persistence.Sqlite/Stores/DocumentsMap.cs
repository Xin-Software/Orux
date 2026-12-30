using Orux.Application.Resources;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Orux.Persistence.Sqlite;

[LedgerTable("Documents")]
internal sealed partial class SqliteDocumentStore
{
    public List<string> MatchDocuments(
        string owner,
        bool personal,
        string? name,
        string terms) =>
        db.Query<string>(
            """
            SELECT d.id FROM documents d JOIN document_search s ON s.rowid=d.rowid
            WHERE document_search MATCH @terms AND d.owner=@owner AND d.personal >= @personal
                AND (@name IS NULL OR d.name=@name) ORDER BY rank,d.rowid DESC LIMIT 20
            """,
            new { owner, personal, name, terms });

    public List<string> MatchDocumentsId(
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

    public List<NextEmbeddingProjection> NextEmbedding(string owner, string model) =>
        db.Query<NextEmbeddingProjection>(
            """
            SELECT e.id,e.revision,e.hash,e.input FROM documents d JOIN document_embeddings e
            ON e.id=d.id AND d.revision=e.revision AND d.hash=e.hash
            WHERE d.owner=@owner AND e.model=@model AND e.vector IS NULL AND e.attempts<3 ORDER
                BY e.attempts,e.rowid LIMIT 1
            """,
            new { owner, model });

    public List<PendingDiscoveriesProjection> PendingDiscoveries(
        string findingType,
        int pageLimit) =>
        db.Query<PendingDiscoveriesProjection>(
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

    public bool HasProcedureEvidence(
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
            new { procedureMemory, procedureId, revision, run, profile }) != null;

    public long? ReadCurrentDocument(
        string owner,
        bool personal,
        string? name,
        string id) =>
        db.Scalar<long?>(
            """
            SELECT d.revision FROM documents d WHERE  d.owner=@owner AND d.personal >=
                @personal AND (@name IS NULL OR d.name=@name) AND d.id=@id
            """,
            new { owner, personal, name, id });

    private List<DocumentProjection> Details(string owner, string id, long? revision) =>
        db.Query<DocumentProjection>(
            """
            SELECT d.run,d.name,d.personal,v.revision,v.version,v.payload,v.links,
                v.created,l.evidence,c.citations
            FROM documents d JOIN document_versions v ON d.id=v.id
            LEFT JOIN learned_documents l ON l.id=v.id AND l.revision=v.revision
            LEFT JOIN reference_citations c ON c.id=v.id AND c.revision=v.revision
            WHERE d.owner=@owner AND d.id=@id AND v.revision=COALESCE(@revision,d.revision)
            """,
            new { owner, id, revision });

    private int DeleteForgetDocumentDocuments(string id) =>
        db.Execute("DELETE FROM documents WHERE id=@id", new { id });

    private int InsertAddDocument(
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

    private int UpdateReviseDocument(string? editId, string hash) =>
        db.Execute(
            """
            UPDATE documents SET revision=revision+1, hash=@hash WHERE id=@editId
            """,
            new { editId, hash });

    public StoredDocument? ReadDocument(string owner, string id, long? revision) =>
        Details(owner, id, revision)
                .Select(r => new StoredDocument(
                    id,
                    r.Run,
                    r.Revision,
                    r.Name,
                    r.Version,
                    JsonSerializer.Deserialize<JsonElement>(r.Payload),
                    JsonSerializer.Deserialize<DocumentLink[]>(r.Links)!,
                    r.Created,
                    r.Personal,
                    r.Evidence is null ? null : JsonSerializer.Deserialize<string[]>(r.Evidence!),
                    r.Citations is null ? null : JsonSerializer.Deserialize<SourceReference[]>(
                        r.Citations!))).SingleOrDefault();

    public Document? Load(string owner, string id) =>
        Details(owner, id, null).Select(r =>
            new Document(id, r.Run, r.Name, r.Personal, r.Version, r.Revision)).SingleOrDefault();

    public bool Forget(Document document)
    {
        DeleteForgetDocumentDocumentSearch(document.Id);
        return DeleteForgetDocumentDocuments(document.Id) == 1;
    }

    public void Save(
        string owner,
        Document document,
        JsonElement payload,
        DocumentLink[] links,
        DocumentIndex? index,
        string? model)
    {
        string id = document.Id;
        string text = payload.GetRawText();
        string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
        if (document.Revision == 1)
            InsertAddDocument(id, owner, document.Run, document.Name, hash, document.Personal);
        else
        {
            UpdateReviseDocument(id, hash);
            ClearExactIndex(id);
            ClearEmbeddings(id);
        }
        InsertWriteDocument(
            id,
            document.Revision,
            document.Version,
            text,
            JsonSerializer.Serialize(links));
        IndexDocument(id, index, payload, model);
    }

    private void IndexDocument(
        string id,
        DocumentIndex? index,
        JsonElement payload,
        string? model)
    {
        IndexText(id, payload.GetRawText());
        if (index == null)
            return;
        foreach (string field in index.Exact)
            if (payload.TryGetProperty(field, out JsonElement value)
                && value.ValueKind == JsonValueKind.String)
                IndexValue(id, value.GetString());
        if (index.Semantic.Length == 0)
            return;
        string input = string.Join(
            "\n",
            index.Semantic.Where(k => payload.TryGetProperty(k, out _)).Select(
                k => payload.GetProperty(k).ToString()));
        if (!string.IsNullOrWhiteSpace(input))
            IndexEmbedding(id, model ?? "", input);
    }

    /// <summary>Projects document data from documents.</summary>
    private sealed class DocumentProjection
    {
        /// <summary>Gets the evidence.</summary>
        public string? Evidence { get; init; }
        /// <summary>Gets the citations.</summary>
        public string? Citations { get; init; }
        /// <summary>Gets the run.</summary>
        public string Run { get; init; } = null!;
        /// <summary>Gets the revision.</summary>
        public long Revision { get; init; }
        /// <summary>Gets the name.</summary>
        public string Name { get; init; } = null!;
        /// <summary>Gets the version.</summary>
        public int Version { get; init; }
        /// <summary>Gets the payload.</summary>
        public string Payload { get; init; } = null!;
        /// <summary>Gets the links.</summary>
        public string Links { get; init; } = null!;
        /// <summary>Gets the created.</summary>
        public string Created { get; init; } = null!;
        /// <summary>Indicates whether personal applies.</summary>
        public bool Personal { get; init; }
    }
}
