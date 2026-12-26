using Dapper;
using Microsoft.Data.Sqlite;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

/// <summary>Owns the SQLite connection and its handlers.</summary>
public sealed partial class SqliteDatabase : IDisposable
{
    private readonly SqliteConnection db;
    private readonly SqliteWriteContext writer;
    private readonly ExecutionComposition runtime;
    private readonly Microsoft.Extensions.DependencyInjection.ServiceProvider messages;

    /// <summary>Gets the resource accounting service used by the store.</summary>
    public IResourceAccounting Accounting => runtime.Accounting;
    /// <summary>Gets the workflow definition store.</summary>
    public IWorkflowDefinitions Definitions => runtime.Definitions;
    /// <summary>Gets the checkpoint contract for workflow extensions.</summary>
    public ICheckpoints Checkpoints => Blocks;
    internal const int SupportedSchema = 13;

    /// <summary>Gets the catalog of workflow resources.</summary>
    public Catalog Catalog { get; }
    private ActiveRunRegistry Active { get; }
    /// <summary>Gets the limits used to govern runs.</summary>
    public ExecutionLimits Limits { get; }

    /// <summary>Opens and initializes the SQLite run store.</summary>
    public SqliteDatabase(
        string path,
        ExecutionLimits? limits = null,
        int databaseMiB = 512,
        Catalog? catalog = null,
        ActiveRunRegistry? active = null,
        bool captureEvidence = true,
        TimeProvider? clock = null)
    {
        Active = active ?? new();
        Catalog = catalog ?? new();
        Limits = limits ?? new ExecutionLimits();
        Limits.Weekly?.Validate();
        db = new(
            new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        if (databaseMiB is < 1 or > 16384)
            throw new InvalidDataException(
                "Application database limit must be 1 to 16384 MiB");
        try
        {
            db.Open();
            db.CreateFunction<string, bool>("orux_active_operation", Active.HasOperation);
            writer = new(db, Catalog);
            runtime =
                new(writer, Catalog, Limits, Active, captureEvidence, clock ?? TimeProvider.System);
            this.captureEvidence = captureEvidence;
            this.clock = clock ?? TimeProvider.System;
            messages = CreateServices();
            ConfigureStorage(databaseMiB);
            int schema = CheckSchema(db, Catalog.Access.Owner);
            Initialize(schema);
            Active.CancellationSettled += Runs.Wake;
        }
        catch
        {
            messages?.Dispose();
            db.Dispose();
            throw;
        }
    }

    internal static bool IntegrityCheck(SqliteConnection connection) =>
        connection.ExecuteScalar<string>("PRAGMA quick_check") == "ok";

    internal static int CheckSchema(SqliteConnection connection, string? owner)
    {
        int schema = connection.ExecuteScalar<int>("PRAGMA user_version");
        if (schema > SupportedSchema)
            throw new InvalidDataException("Unsupported application database version");
        if (schema is not (0 or SupportedSchema))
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

    /// <summary>Releases the database connection and dispatch signal.</summary>
    public void Dispose()
    {
        messages.Dispose();
        Active.CancellationSettled -= Runs.Wake;
        db.Dispose();
        Runs.Stop();
    }
    private void ConfigureStorage(int databaseMiB)
    {
        // Every SQLite index needs a root page. Leave room for data in a new minimum-size
        // ledger. Existing ledgers retain their page size and never require an implicit VACUUM.
        if (databaseMiB == 1 && writer.Scalar("PRAGMA page_count") is 0L)
            writer.Execute("PRAGMA page_size=1024");
        long pages = databaseMiB * 1048576L / Convert.ToInt64(writer.Scalar("PRAGMA page_size"));
        if (Convert.ToInt64(writer.Scalar($"PRAGMA max_page_count={pages}")) > pages)
            throw new InvalidDataException("Application database already exceeds configured limit");
        writer.Execute("PRAGMA journal_mode=WAL");
        writer.Execute("PRAGMA foreign_keys=ON");
    }
}
