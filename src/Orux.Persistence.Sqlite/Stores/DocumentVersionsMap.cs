namespace Orux.Persistence.Sqlite;

[LedgerTable("DocumentVersions")]
internal sealed partial class SqliteDocumentStore
{
    private int InsertWriteDocument(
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
