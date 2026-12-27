namespace Orux.Persistence.Sqlite;

[LedgerTable("MemoryChallenges")]
internal sealed partial class SqliteDocumentStore
{
    public void IndexChallenge(string target, string source) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO memory_challenges(target, source) VALUES(@target,@source)
            """,
            new { target, source });
}
