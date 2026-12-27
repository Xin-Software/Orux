namespace Orux.Persistence.Sqlite;

[LedgerTable("DocumentEmbeddings")]
internal sealed partial class SqliteDocumentStore
{
    public long? LatestDocumentPosition() =>
        db.Scalar<long?>("SELECT max(rowid) FROM document_embeddings");

    public List<VectorsProjection> ReadVectors(
        string owner,
        bool personal,
        string? name,
        string model,
        long cursor,
        long last) =>
        db.Query<VectorsProjection>(
            """
            SELECT e.rowid,e.id,e.revision, CASE WHEN e.model=@model THEN e.vector END AS
                Vector FROM document_embeddings e CROSS JOIN documents d ON d.id=e.id
            AND d.revision=e.revision AND d.hash=e.hash
            WHERE e.rowid>@cursor AND e.rowid<=@last AND d.owner=@owner AND d.personal >=
                @personal AND (@name IS NULL OR d.name=@name)  ORDER BY e.rowid LIMIT 64
            """,
            new { owner, personal, name, model, cursor, last });

    private int ClearEmbeddings(string? editId) =>
        db.Execute("DELETE FROM document_embeddings WHERE id=@editId", new { editId });

    private int IndexEmbedding(string id, string model, string input) =>
        db.Execute(
            """
            INSERT INTO document_embeddings(id,revision,hash,model,input)
            SELECT id,revision,hash,@model,@input FROM documents WHERE id=@id
            """,
            new { id, model, input });

    public int FinishEmbedding(
        string jobId,
        long revision,
        string hash,
        string model,
        string? vector) =>
        db.Execute(
            """
            UPDATE document_embeddings SET vector=@vector,attempts=attempts+1
            WHERE id=@jobId AND revision=@revision AND hash=@hash AND model=@model
            """,
            new { jobId, revision, hash, model, vector });
}
