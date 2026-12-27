namespace Orux.Persistence.Sqlite;

[LedgerTable("DialogueExclusions")]
internal sealed partial class SqliteConversationStore
{
    public int InsertAttend(string eventArg) =>
        db.Execute(
            "INSERT OR IGNORE INTO dialogue_exclusions(event) VALUES(@eventArg)",
            new { eventArg });
}
