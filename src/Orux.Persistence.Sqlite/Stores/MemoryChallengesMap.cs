namespace Orux.Persistence.Sqlite;

internal sealed class MemoryChallengesMap(SqliteWriteContext db)
{
    internal int InsertIndexAssociations(string target, string source) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO memory_challenges(target, source) VALUES(@target,@source)
            """,
            new { target, source });
}
