using Orux.Application;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

/// <summary>Connects an embedded application runtime to SQLite.</summary>
public sealed class SqliteDatabase : ApplicationLedger
{
    /// <summary>Opens and initializes the SQLite run store.</summary>
    public SqliteDatabase(
        string path,
        ExecutionLimits? limits = null,
        int databaseMiB = 512,
        Catalog? catalog = null,
        ActiveRunRegistry? active = null,
        bool captureEvidence = true,
        TimeProvider? clock = null)
        : this(
            new SqliteStorage(path, databaseMiB),
            limits,
            catalog,
            active ?? new(),
            captureEvidence,
            clock)
    {
    }

    internal SqliteDatabase(
        SqliteStorage storage,
        ExecutionLimits? limits,
        Catalog? catalog,
        ActiveRunRegistry active,
        bool captureEvidence,
        TimeProvider? clock = null)
        : base(
            storage.Open(active),
            limits,
            catalog,
            active,
            captureEvidence,
            clock)
    {
    }
}
