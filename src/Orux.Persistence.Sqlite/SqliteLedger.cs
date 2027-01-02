using Orux.Application.Runs;
using Dapper;
using Microsoft.Data.Sqlite;

namespace Orux.Persistence.Sqlite;

internal sealed class SqliteLedger : IDisposable
{
    private readonly SqliteConnection db;
    internal SqliteWriteContext Writer { get; }

    internal SqliteLedger(string path, int databaseMiB, ActiveRunRegistry active, string? owner)
    {
        db = new(
            new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        if (databaseMiB is < 1 or > 16384)
            throw new InvalidDataException(
                "Application database limit must be 1 to 16384 MiB");
        try
        {
            db.Open();
            db.CreateFunction<string, bool>("orux_active_operation", active.HasOperation);
            Writer = new(db);
            int schema = CheckSchema(db, owner);
            ConfigureStorage(databaseMiB);
            new SchemaInitialization(Writer).Initialize(schema);
        }
        catch
        {
            db.Dispose();
            throw;
        }
    }

    /// <inheritdoc />
    public void Dispose() => db.Dispose();

    internal static bool IntegrityCheck(SqliteConnection connection) =>
        connection.ExecuteScalar<string>("PRAGMA quick_check") == "ok";

    internal static int CheckSchema(SqliteConnection connection, string? owner)
    {
        int schema = connection.ExecuteScalar<int>("PRAGMA user_version");
        if (schema > SchemaInitialization.SupportedSchema)
            throw new InvalidDataException("Unsupported application database version");
        if (schema == 0 && connection.ExecuteScalar("SELECT 1 FROM sqlite_schema LIMIT 1") == null)
            return 0;
        if (schema != SchemaInitialization.SupportedSchema)
            throw new InvalidDataException(
                "Obsolete database. Reset Orux state by selecting a fresh ORUX_STATE directory.");
        if (owner != null)
            CheckOwner(connection, owner);
        return schema;
    }

    private static void CheckOwner(SqliteConnection connection, string owner)
    {
        // Merging distinct owners can collide on idempotency keys and session defaults.
        const string sql = """
            SELECT 1 FROM runs WHERE owner<>@owner
            UNION ALL SELECT 1 FROM sessions WHERE owner<>@owner
            UNION ALL SELECT 1 FROM preferences WHERE owner<>@owner LIMIT 1
            """;
        if (connection.ExecuteScalar(sql, new { owner }) != null)
        {
            throw new InvalidDataException(
                "Incompatible ledger ownership. Archive the original database "
                    + "and start with a fresh ORUX_STATE directory.");
        }
    }

    private void ConfigureStorage(int databaseMiB)
    {
        // Every SQLite index needs a root page. Leave room for data in a new minimum-size
        // ledger. Existing ledgers retain their page size and never require an implicit VACUUM.
        if (databaseMiB == 1 && Writer.Scalar("PRAGMA page_count") is 0L)
            Writer.Execute("PRAGMA page_size=1024");
        long pages = databaseMiB * 1048576L / Convert.ToInt64(Writer.Scalar("PRAGMA page_size"));
        if (Convert.ToInt64(Writer.Scalar($"PRAGMA max_page_count={pages}")) > pages)
            throw new InvalidDataException("Application database already exceeds configured limit");
        Writer.Execute("PRAGMA journal_mode=WAL");
        Writer.Execute("PRAGMA foreign_keys=ON");
    }
}
