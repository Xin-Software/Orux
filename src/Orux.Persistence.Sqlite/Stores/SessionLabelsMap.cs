namespace Orux.Persistence.Sqlite;

internal sealed class SessionLabelsMap(SqliteWriteContext db)
{
    internal int Upsert(string session, string? title, bool archived) =>
        db.Execute(
            """
            INSERT INTO session_labels(session, title, archived) VALUES(@session,@title,
                @archived) ON CONFLICT(session) DO UPDATE SET title=excluded.title,
                archived=excluded.archived
            """,
            new { session, title, archived });
}
