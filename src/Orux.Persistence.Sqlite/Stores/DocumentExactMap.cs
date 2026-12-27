namespace Orux.Persistence.Sqlite;

internal sealed class SqliteDocumentExactMap(SqliteWriteContext db) : DocumentExactMap
{
    public override int DeleteReviseDocument(string? editId) =>
        db.Execute("DELETE FROM document_exact WHERE id=@editId", new { editId });

    public override int InsertIndexDocument(string id, string? value) =>
        db.Execute(
            "INSERT OR IGNORE INTO document_exact(id, value) VALUES(@id,@value)",
            new { id, value });
}
