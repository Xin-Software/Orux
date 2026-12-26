namespace Orux.Persistence.Sqlite;

internal sealed class SqliteDocumentVersionsMap(SqliteWriteContext db) : DocumentVersionsMap
{
    internal override int InsertWriteDocument(
        string id,
        long revision,
        int version,
        string payload,
        string links) =>
        db.Execute(
            """
            INSERT INTO document_versions(id,revision,version,payload,links)
            VALUES(@id,@revision,@version,@payload,@links)
            """,
            new { id, revision, version, payload, links });
}
