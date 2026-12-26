using Microsoft.Data.Sqlite;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

/// <summary>Owns the SQLite connection and its handlers.</summary>
public sealed partial class SqliteDatabase : IDisposable
{
    private readonly SqliteLedger storage;
    private readonly LedgerSession writer;
    private readonly ExecutionComposition runtime;
    private readonly Microsoft.Extensions.DependencyInjection.ServiceProvider messages;

    /// <summary>Gets the resource accounting service used by the store.</summary>
    public IResourceAccounting Accounting => runtime.Accounting;
    /// <summary>Gets the workflow definition store.</summary>
    public IWorkflowDefinitions Definitions => runtime.Definitions;
    /// <summary>Gets the checkpoint contract for workflow extensions.</summary>
    public ICheckpoints Checkpoints => Blocks;
    internal const int SupportedSchema = SchemaInitialization.SupportedSchema;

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
        storage = new(path, databaseMiB, Active);
        try
        {
            writer = new(storage.Writer, Catalog);
            runtime = new(
                writer,
                Catalog,
                Limits,
                Active,
                captureEvidence,
                clock ?? TimeProvider.System);
            this.captureEvidence = captureEvidence;
            this.clock = clock ?? TimeProvider.System;
            messages = CreateServices();
            var schema = new SchemaInitialization(
                storage.Writer,
                Memory.IndexDialogueLinks,
                Tools.ReleaseIfIdle,
                Catalog.Access.RefreshEnvironments == null ? null : Access.RecoverEnvironments);
            schema.Initialize(storage.Schema(Catalog.Access.Owner));
            Active.CancellationSettled += Runs.Wake;
        }
        catch
        {
            messages?.Dispose();
            storage.Dispose();
            throw;
        }
    }

    internal static bool IntegrityCheck(SqliteConnection connection) =>
        SqliteLedger.IntegrityCheck(connection);

    internal static int CheckSchema(SqliteConnection connection, string? owner) =>
        SqliteLedger.CheckSchema(connection, owner);

    /// <summary>Releases the database connection and dispatch signal.</summary>
    public void Dispose()
    {
        messages.Dispose();
        Active.CancellationSettled -= Runs.Wake;
        storage.Dispose();
        Runs.Stop();
    }
}
