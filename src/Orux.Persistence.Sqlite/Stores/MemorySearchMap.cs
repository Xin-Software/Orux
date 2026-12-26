namespace Orux.Persistence.Sqlite;

internal sealed class SqliteMemorySearchMap(SqliteWriteContext db) : MemorySearchMap
{
    internal override int Delete(long id) =>
        db.Execute("DELETE FROM memory_search WHERE rowid=@id", new { id });

    internal override int Insert(long rowid, string content) =>
        db.Execute(
            """
            INSERT OR REPLACE INTO memory_search(rowid,content) VALUES(@rowid,@content)
            """,
            new { rowid, content });
}
