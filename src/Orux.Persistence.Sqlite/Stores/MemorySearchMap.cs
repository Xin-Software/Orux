namespace Orux.Persistence.Sqlite;

[LedgerTable("MemorySearch")]
internal sealed partial class SqliteMemoryStore
{
    private int RemoveNoteIndex(long id) =>
        db.Execute("DELETE FROM memory_search WHERE rowid=@id", new { id });

    private int IndexNote(long rowid, string content) =>
        db.Execute(
            """
            INSERT OR REPLACE INTO memory_search(rowid,content) VALUES(@rowid,@content)
            """,
            new { rowid, content });
}
