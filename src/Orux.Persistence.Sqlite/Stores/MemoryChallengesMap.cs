namespace Orux.Persistence.Sqlite;

internal sealed class SqliteMemoryChallengesMap(SqliteWriteContext db) : MemoryChallengesMap
{
    public override int InsertIndexAssociations(string target, string source) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO memory_challenges(target, source) VALUES(@target,@source)
            """,
            new { target, source });
}
