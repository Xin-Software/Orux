namespace Orux.Persistence.Sqlite;

internal sealed class PromptChangesMap(SqliteWriteContext db)
{
    internal int InsertComparePrompt(string attempt, string previous, string section, long bytes) =>
        db.Execute(
            """
            INSERT INTO prompt_changes(attempt, previous, section, bytes) VALUES(@attempt,
                @previous,@section,@bytes)
            """,
            new { attempt, previous, section, bytes });
}
