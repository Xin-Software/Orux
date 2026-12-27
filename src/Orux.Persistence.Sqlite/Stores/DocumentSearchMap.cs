namespace Orux.Persistence.Sqlite;

[LedgerTable("DocumentSearch")]
internal sealed partial class SqliteDocumentStore
{
    private int DeleteForgetDocumentDocumentSearch(string id) =>
        db.Execute(
            """
            DELETE FROM document_search WHERE rowid=(SELECT rowid FROM documents WHERE id=@id)
            """,
            new { id });

    private int IndexText(string id, string payload) =>
        db.Execute(
            """
            INSERT OR REPLACE INTO document_search(rowid,content)
            SELECT rowid,(SELECT group_concat(atom,' ') FROM json_tree(@payload) WHERE atom IS
                NOT NULL)
            FROM documents WHERE id=@id
            """,
            new { id, payload });
}
