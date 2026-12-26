namespace Orux.Persistence.Sqlite;

internal sealed class DialogueExclusionsMap(SqliteWriteContext db)
{
    internal int InsertAttend(string eventArg) =>
        db.Execute(
            "INSERT OR IGNORE INTO dialogue_exclusions(event) VALUES(@eventArg)",
            new { eventArg });
}
