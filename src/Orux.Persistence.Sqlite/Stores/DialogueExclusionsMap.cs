namespace Orux.Persistence.Sqlite;

internal sealed class SqliteDialogueExclusionsMap(SqliteWriteContext db) : DialogueExclusionsMap
{
    internal override int InsertAttend(string eventArg) =>
        db.Execute(
            "INSERT OR IGNORE INTO dialogue_exclusions(event) VALUES(@eventArg)",
            new { eventArg });
}
