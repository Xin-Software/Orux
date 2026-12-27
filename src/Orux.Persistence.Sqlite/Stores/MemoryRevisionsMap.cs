namespace Orux.Persistence.Sqlite;

[LedgerTable("MemoryRevisions")]
internal sealed partial class SqliteMemoryStore
{
    private int RemoveRevisions(long id) =>
        db.Execute("DELETE FROM memory_revisions WHERE memory=@id", new { id });

    private int RecordRevision(long memory, long revision, string text) =>
        db.Execute(
            """
            INSERT INTO memory_revisions(memory,revision,document) VALUES(@memory,@revision,
                json_object('text',@text))
            """,
            new { memory, revision, text });
}
