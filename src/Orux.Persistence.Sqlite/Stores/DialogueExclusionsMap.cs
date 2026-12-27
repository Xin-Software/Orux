namespace Orux.Persistence.Sqlite;

[LedgerTable("DialogueExclusions")]
internal sealed partial class SqliteConversationStore
{
    public void ExcludeDialogue(string eventArg) =>
        db.Execute(
            "INSERT OR IGNORE INTO dialogue_exclusions(event) VALUES(@eventArg)",
            new { eventArg });
}
