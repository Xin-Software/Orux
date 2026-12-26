namespace Orux.Persistence.Sqlite;

internal sealed class SessionProvidersMap(SqliteWriteContext db)
{
    internal object? ReadRecordResource(string session, string resourceId) =>
        db.Scalar(
            """
            SELECT revision FROM session_providers WHERE session=@session AND
                provider=@resourceId
            """,
            new { session, resourceId });

    internal int InsertRecordResource(string session, string provider, string revision) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO session_providers(session, provider, revision)
                VALUES(@session,@provider,@revision)
            """,
            new { session, provider, revision });
}
