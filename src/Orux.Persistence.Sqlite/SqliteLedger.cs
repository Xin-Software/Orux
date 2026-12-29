using Orux.Application;
using Dapper;
using Microsoft.Data.Sqlite;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed class SqliteLedger : ILedgerConnection
{
    private readonly SqliteConnection db;
    internal SqliteWriteContext Writer { get; }

    internal SqliteLedger(string path, int databaseMiB, ActiveRunRegistry active)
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
            RunReader = new SqliteRunReader(Writer);
            RunStore = new SqliteRunStore(Writer);
            ConfigureStorage(databaseMiB);
        }
        catch
        {
            db.Dispose();
            throw;
        }
    }

    T IProjectionScope.Read<T>(Func<T> projection) => Writer.Read(projection);

    StoragePages IStorageStatistics.Read() => new(
        "SQLite",
        Writer.Scalar<long>("PRAGMA page_count"),
        Writer.Scalar<long>("PRAGMA freelist_count"),
        Writer.Scalar<long>("PRAGMA page_size"),
        Writer.Scalar<long>("PRAGMA max_page_count"));

    private SqliteRunReader RunReader { get; }
    IRunReader ILedgerConnection.RunReader => RunReader;
    IRunDispatchReader ILedgerConnection.DispatchReader => RunReader;
    public IRunStore RunStore { get; }

    LedgerStorage ILedgerConnection.Writer => Writer;
    ILedgerTransaction ILedgerConnection.Transactions => new SqliteUnitOfWork(Writer);

    void ILedgerConnection.Initialize(
        string? owner,
        Func<bool> indexLinks,
        Action<string> release,
        Func<int>? recover) =>
        new SchemaInitialization(Writer, indexLinks, release, recover)
            .Initialize(CheckSchema(db, owner));

    /// <inheritdoc />
    public void Dispose() => db.Dispose();

    internal static bool IntegrityCheck(SqliteConnection connection) =>
        connection.ExecuteScalar<string>("PRAGMA quick_check") == "ok";

    internal static int CheckSchema(SqliteConnection connection, string? owner)
    {
        int schema = connection.ExecuteScalar<int>("PRAGMA user_version");
        if (schema > SchemaInitialization.SupportedSchema)
            throw new InvalidDataException("Unsupported application database version");
        if (schema is not (0 or SchemaInitialization.SupportedSchema))
            throw new InvalidDataException(
                "Obsolete database. Reset Orux state by selecting a fresh ORUX_STATE directory.");
        if (schema != 0 && owner != null)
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
                "Incompatible ledger ownership. Archive the original database pair "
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
