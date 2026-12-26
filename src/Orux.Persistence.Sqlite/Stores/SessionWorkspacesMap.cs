namespace Orux.Persistence.Sqlite;

internal sealed class SessionWorkspacesMap(SqliteWriteContext db)
{
    internal List<string> Request(string session) =>
        db.Query<string>(
            """
            SELECT 'session/'||@session UNION ALL SELECT 'workspace/'||workspace FROM
                session_workspaces WHERE session=@session
            UNION ALL SELECT 'environment/'||environment FROM session_environments WHERE
                session=@session
            """,
            new { session });

    internal int Insert(string session, string workspace, string revision) =>
        db.Execute(
            """
            INSERT INTO session_workspaces(session, workspace, revision) VALUES(@session,
                @workspace,@revision)
            """,
            new { session, workspace, revision });
}
