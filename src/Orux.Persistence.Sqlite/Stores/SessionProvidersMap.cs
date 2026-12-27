namespace Orux.Persistence.Sqlite;

[LedgerTable("SessionProviders")]
internal sealed partial class SqliteSessionStore
{
    public object? ReadRecordResource(string session, string resourceId) =>
        db.Scalar(
            """
            SELECT revision FROM session_providers WHERE session=@session AND
                provider=@resourceId
            """,
            new { session, resourceId });

    public int InsertRecordResource(string session, string provider, string revision) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO session_providers(session, provider, revision)
                VALUES(@session,@provider,@revision)
            """,
            new { session, provider, revision });
}
