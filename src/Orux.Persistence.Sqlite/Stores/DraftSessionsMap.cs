namespace Orux.Persistence.Sqlite;

internal sealed class DraftSessionsMap(SqliteWriteContext db)
{
    internal int Insert(string session, string version) =>
        db.Execute(
            """
            INSERT INTO draft_sessions(session, version) VALUES(@session,@version)
            """,
            new { session, version });
}
