using Orux.Application.Accounting;
using Orux.Application.Resources;
using Orux.Application.RunManagement;
using Orux.Application;

namespace Orux.Persistence.Sqlite;

/// <summary>Connects an embedded application runtime to SQLite.</summary>
public static class SqliteDatabase
{
    /// <summary>Opens and initializes the SQLite run store.</summary>
    public static ApplicationRuntime Open(
        string path,
        ExecutionLimits? limits = null,
        int databaseMiB = 512,
        Catalog? catalog = null,
        ActiveRunRegistry? active = null,
        bool captureEvidence = true,
        TimeProvider? clock = null,
        Action<Microsoft.Extensions.DependencyInjection.IServiceCollection>? configure = null)
        => Open(
            new SqliteStorage(path, databaseMiB),
            limits,
            catalog,
            active ?? new(),
            captureEvidence,
            clock,
            configure);

    /// <summary>Creates a runtime for the configured storage and cancellation registry.</summary>
    public static ApplicationRuntime Open(
        SqliteStorage storage,
        ExecutionLimits? limits,
        Catalog? catalog,
        ActiveRunRegistry active,
        bool captureEvidence,
        TimeProvider? clock = null,
        Action<Microsoft.Extensions.DependencyInjection.IServiceCollection>? configure = null)
        => new(
            storage.CreateServices(active),
            limits,
            catalog,
            active,
            captureEvidence,
            clock,
            configure);
}
