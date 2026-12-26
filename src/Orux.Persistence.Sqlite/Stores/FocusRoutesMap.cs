namespace Orux.Persistence.Sqlite;

internal sealed class SqliteFocusRoutesMap(SqliteWriteContext db) : FocusRoutesMap
{
    internal override int InsertFocusConversation(string thread, string focus, string objective) =>
        db.Execute(
            """
            INSERT OR REPLACE INTO focus_routes(thread, focus, objective) VALUES(@thread,@focus,
                @objective)
            """,
            new { thread, focus, objective });
}
