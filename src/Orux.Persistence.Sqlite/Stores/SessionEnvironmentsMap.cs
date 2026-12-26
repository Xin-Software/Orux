namespace Orux.Persistence.Sqlite;

internal sealed class SessionEnvironmentsMap(SqliteWriteContext db)
{
    internal object? GetEnvironmentBySession(string session) =>
        db.Scalar(
            "SELECT environment FROM session_environments WHERE session=@session",
            new { session });

    internal object? GetRevisionBySession(string sessionId) =>
        db.Scalar(
            "SELECT revision FROM session_environments WHERE session=@sessionId",
            new { sessionId });

    internal object? ReadObjectiveProgress(string run) =>
        db.Scalar(
            """
            SELECT substr(environment,2) FROM session_environments e
            JOIN runs r ON e.session=r.session WHERE r.id=@run
            """,
            new { run });

    internal object? ReadSessionProfile(string sessionId) =>
        db.Scalar(
            """
            SELECT substr(environment,2) FROM session_environments WHERE session=@sessionId
            """,
            new { sessionId });

    internal int InsertPinProfile(string session, string environment, string revision) =>
        db.Execute(
            """
            INSERT INTO session_environments(session, environment, revision) VALUES(@session,
                @environment,@revision)
            """,
            new { session, environment, revision });
}
