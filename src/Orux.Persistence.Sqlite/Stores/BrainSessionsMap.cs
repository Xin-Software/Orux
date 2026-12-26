namespace Orux.Persistence.Sqlite;

internal sealed class BrainSessionsMap(SqliteWriteContext db)
{
    internal long? HasSession(string sessionId) =>
        db.Scalar<long?>(
            "SELECT 1 FROM brain_sessions WHERE session=@sessionId", new { sessionId });

    internal long? ReadProtectedWorkflow(string id) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM brain_sessions b JOIN sessions s ON s.id=b.session
            WHERE s.workflow=@id LIMIT 1
            """,
            new { id });

    internal int InsertPinBrain(string session) =>
        db.Execute("INSERT INTO brain_sessions(session) VALUES(@session)", new { session });
}
