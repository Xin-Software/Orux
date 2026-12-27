namespace Orux.Persistence.Sqlite;

[LedgerTable("DocumentExact")]
internal sealed partial class SqliteDocumentStore
{
    private int ClearExactIndex(string? editId) =>
        db.Execute("DELETE FROM document_exact WHERE id=@editId", new { editId });

    private int IndexValue(string id, string? value) =>
        db.Execute(
            "INSERT OR IGNORE INTO document_exact(id, value) VALUES(@id,@value)",
            new { id, value });
}
