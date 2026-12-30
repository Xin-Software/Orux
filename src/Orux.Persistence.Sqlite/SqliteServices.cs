using Orux.Application.Administration;
using Orux.Application.Resources;
using Orux.Application.Runs;
using Orux.Application;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Xin.Libs.Results;

namespace Orux.Persistence.Sqlite;

/// <summary>Opens independent ledgers using the configured database path and size limit.</summary>
public sealed class SqliteStorage(string path, int databaseMiB)
{
    internal IServiceCollection CreateServices(ActiveRunRegistry active)
    {
        var services = new ServiceCollection();
        services.AddSingleton(sp =>
            new SqliteLedger(
                path,
                databaseMiB,
                active,
                sp.GetRequiredService<Catalog>().Access.Owner));
        services.AddSingleton(sp => sp.GetRequiredService<SqliteLedger>().Writer);
        services.AddSingleton<ICommandTransaction>(Writer);
        services.AddSingleton<IProjectionScope>(Writer);
        services.AddSingleton<IStorageStatistics>(Writer);
        services.AddSingleton<ICommitActions>(Writer);
        services.AddSingleton<ILedgerSynchronization>(Writer);
        services.AddSingleton<ITransactionPreview>(Writer);
        services.AddSingleton<IExecutionChanges, ExecutionChanges>();
        services.AddSingleton<IRunStore, SqliteRunStore>();
        services.AddSingleton<SqliteRunReader>();
        services.AddSingleton<IRunReader>(sp => sp.GetRequiredService<SqliteRunReader>());
        services.AddSingleton<IRunDispatchReader>(sp => sp.GetRequiredService<SqliteRunReader>());
        Add<IBrainStore, IBrainReader, SqliteBrainStore>();
        Add<ICheckpointStore, ICheckpointReader, SqliteCheckpointStore>();
        Add<IContextStore, IContextReader, SqliteContextStore>();
        Add<IConversationStore, IConversationReader, SqliteConversationStore>();
        Add<IDiscoveryStore, IDiscoveryReader, SqliteDiscoveryStore>();
        Add<IDispatchStore, IDispatchReader, SqliteDispatchStore>();
        Add<IDocumentStore, IDocumentReader, SqliteDocumentStore>();
        Add<IRunMetadataStore, IRunMetadataReader, SqliteRunMetadataStore>();
        Add<IInvocationStore, IInvocationReader, SqliteInvocationStore>();
        Add<IInteractionStore, IInteractionReader, SqliteInteractionStore>();
        Add<IActivityStore, IActivityReader, SqliteActivityStore>();
        Add<IWorkflowStateStore, IWorkflowStateReader, SqliteWorkflowStateStore>();
        Add<IEvidenceStore, IEvidenceReader, SqliteEvidenceStore>();
        Add<IExternalOperationStore, IExternalOperationReader, SqliteExternalOperationStore>();
        Add<IRunRecordStore, IRunRecordReader, SqliteRunRecordStore>();
        Add<IGrantStore, IGrantReader, SqliteGrantStore>();
        Add<IMemoryStore, IMemoryReader, SqliteMemoryStore>();
        Add<IPromiseStore, IPromiseReader, SqlitePromiseStore>();
        Add<IRelationshipStore, IRelationshipReader, SqliteRelationshipStore>();
        Add<ISessionStateStore, ISessionStateReader, SqliteSessionStore>();
        Add<ITaskStore, ITaskReader, SqliteTaskStore>();
        Add<IUsageStore, IUsageReader, SqliteUsageStore>();
        Add<IWorkflowStore, IWorkflowReader, SqliteWorkflowStore>();
        return services;

        static SqliteWriteContext Writer(IServiceProvider sp) =>
            sp.GetRequiredService<SqliteWriteContext>();

        void Add<TStore, TReader, TImplementation>()
            where TReader : class
            where TStore : class, TReader
            where TImplementation : class, TStore
        {
            services.AddSingleton<TStore, TImplementation>();
            services.AddSingleton<TReader>(sp => sp.GetRequiredService<TStore>());
        }
    }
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
        services.AddScoped(sp => new SqliteAdministration(
            path,
            writeOwner,
            writeOwner == null ? null : sp.GetRequiredService<ProviderRemovalEdit>()));
        services.AddScoped<IAdministrationReader>(
            sp => sp.GetRequiredService<SqliteAdministration>());
        services.AddScoped<ICommandTransaction>(
            sp => sp.GetRequiredService<SqliteAdministration>());
    }

    /// <summary>Identifies a capacity failure for transport error reporting.</summary>
    public static bool IsFull(Exception error) =>
        error is SqliteException { SqliteErrorCode: 13 };
}

internal sealed class SqliteAdministration : IAdministrationReader, ICommandTransaction, IDisposable
{
    private readonly SqliteConnection? connection;
    private readonly SqliteWriteContext? writer;
    private readonly bool writable;

    private readonly ProviderRemovalEdit? edit;

    internal SqliteAdministration(string? path, string? writeOwner, ProviderRemovalEdit? edit)
    {
        this.edit = edit;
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
    public Result<T> ExecuteCommand<T>(
        Func<Result<T>> operation,
        CancellationToken cancellation,
        bool recoverable)
    {
        if (!writable)
            throw new InvalidOperationException("Read-only administration session.");
        cancellation.ThrowIfCancellationRequested();
        // The file is the only durable write. Keep admissions excluded until replacement.
        // Before first start the host holds the offline file lock instead.
        return writer == null ? ValidateAndApply() : writer.Guard(ValidateAndApply);

        Result<T> ValidateAndApply()
        {
            Result<T> result = operation();
            if (result.IsSuccess)
            {
                cancellation.ThrowIfCancellationRequested();
                edit!.Apply();
            }
            return result;
        }
    }

    /// <inheritdoc />
    public LedgerStatus Status()
    {
        StatusProjection counts = SqliteRunMetadataStore.ReadStatusCounts(Database);
        return new(counts.Published, counts.Active, counts.Pending);
    }

    /// <inheritdoc />
    public bool HasCheckpoints()
    {
        try
        {
            return SqliteCheckpointStore.Exists(Database);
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
    public bool HasCheckout() => SqliteSessionStore.HasHolder(Database);

    /// <inheritdoc />
    public bool RequiresDrain() => SqliteRunMetadataStore.RequiresDrain(Database);

    /// <inheritdoc />
    public bool ProtectsProvider(string name) =>
        writer != null && new SqliteRunMetadataStore(writer).ProtectsProvider(name);

    /// <inheritdoc />
    public IEnumerable<string> PublishedBodies() =>
        writer == null ? [] : new SqliteWorkflowStore(writer).PublishedBodies();

    /// <inheritdoc />
    public List<string> TypeConsumers(string id) =>
        SqliteWorkflowStore.TypeConsumers(Database, "global:" + id + "@*", "global:" + id);

    /// <inheritdoc />
    public void Dispose() => connection?.Dispose();
}
