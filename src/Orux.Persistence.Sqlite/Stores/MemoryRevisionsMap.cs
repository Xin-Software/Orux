namespace Orux.Persistence.Sqlite;

internal sealed class SqliteMemoryRevisionsMap(SqliteWriteContext db) : MemoryRevisionsMap
{
    internal override int Delete(long id) =>
        db.Execute("DELETE FROM memory_revisions WHERE memory=@id", new { id });

    internal override int Insert(long memory, long revision, string text) =>
        db.Execute(
            """
            INSERT INTO memory_revisions(memory,revision,document) VALUES(@memory,@revision,
                json_object('text',@text))
            """,
            new { memory, revision, text });
}
