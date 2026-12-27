using Orux.Application;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Orux.Core;
using Orux.Core.Messaging;

namespace Orux.Persistence.Sqlite;

/// <summary>Opens independent ledgers using the configured database path and size limit.</summary>
public sealed class SqliteStorage(string path, int databaseMiB)
{
    /// <summary>Opens a connection owned by the calling runtime.</summary>
    public ILedgerConnection Open(ActiveRunRegistry active) =>
        new SqliteLedger(path, databaseMiB, active);
}

/// <summary>Creates runtime ledgers and registers offline database services.</summary>
public static class SqliteServices
{
    /// <summary>Registers the ledger factory without opening the database.</summary>
    public static void AddOruxSqlite(
        this IServiceCollection services,
        string path,
        int databaseMiB) =>
        services.AddSingleton(new SqliteStorage(path, databaseMiB));

    /// <summary>Registers read-only inspection or provider edits for an owner.</summary>
    public static void AddSqliteAdministration(
        this IServiceCollection services,
        string? path,
        string? writeOwner = null)
    {
        services.AddScoped(_ => new SqliteAdministration(path, writeOwner));
        services.AddScoped<IAdministrationStore>(
            sp => sp.GetRequiredService<SqliteAdministration>());
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<SqliteAdministration>());
    }

    /// <summary>Identifies a capacity failure for transport error reporting.</summary>
    public static bool IsFull(Exception error) =>
        error is SqliteException { SqliteErrorCode: 13 };
}

internal sealed class SqliteAdministration : IAdministrationStore, IUnitOfWork, IDisposable
{
    private readonly SqliteConnection? connection;
    private readonly SqliteWriteContext? writer;
    private readonly bool writable;

    internal SqliteAdministration(string? path, string? writeOwner)
    {
        writable = writeOwner != null;
        if (path == null && writable)
            return;
        ArgumentNullException.ThrowIfNull(path);
        connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = writable ? SqliteOpenMode.ReadWrite : SqliteOpenMode.ReadOnly,
            Pooling = false,
        }.ToString());
        try
        {
            connection.Open();
            if (writable)
            {
                SqliteLedger.CheckSchema(connection, writeOwner);
                writer = new SqliteWriteContext(connection);
            }
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    private SqliteConnection Database =>
        connection ?? throw new InvalidOperationException("No ledger is open.");

    /// <inheritdoc />
    public Result<T> Execute<T>(
        Func<Result<T>> operation,
        CancellationToken cancellation,
        bool recoverable)
    {
        if (!writable)
            throw new InvalidOperationException("Read-only administration session.");
        cancellation.ThrowIfCancellationRequested();
        // Before first start, the host holds the offline file lock instead.
        if (writer == null)
            return operation();
        return writer.Write(operation, result => result.Error == null, cancellation, recoverable);
    }

    /// <inheritdoc />
    public LedgerStatus Status()
    {
        RunsMap.Status counts = SqliteRunsMap.ReadStatusCounts(Database);
        return new(counts.Published, counts.Active, counts.Pending);
    }

    /// <inheritdoc />
    public bool HasCheckpoints()
    {
        try
        {
            return SqliteExecutionCheckpointsMap.Exists(Database);
        }
        catch (SqliteException error) when (error.SqliteErrorCode is 11 or 26)
        {
            return false;
        }
    }

    /// <inheritdoc />
    public void Verify(string? owner)
    {
        if (!SqliteLedger.IntegrityCheck(Database))
            throw new InvalidDataException(
                "SQLite integrity check failed. Restore a verified backup.");
        if (owner != null)
            SqliteLedger.CheckSchema(Database, owner);
    }

    /// <inheritdoc />
    public bool HasCheckout() => SqliteCheckoutsMap.HasHolder(Database);

    /// <inheritdoc />
    public bool RequiresDrain() => SqliteRunsMap.RequiresDrain(Database);

    /// <inheritdoc />
    public bool ProtectsProvider(string name) =>
        writer?.Execution.Runs.ProtectsProvider(name) ?? false;

    /// <inheritdoc />
    public IEnumerable<string> PublishedBodies() =>
        writer?.Workflow.WorkflowFiles.PublishedBodies() ?? [];

    /// <inheritdoc />
    public List<string> TypeConsumers(string id) =>
        SqliteWorkflowRevisionsMap.TypeConsumers(Database, "global:" + id + "@*", "global:" + id);

    /// <inheritdoc />
    public void Dispose() => connection?.Dispose();
}
