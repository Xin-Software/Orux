using Orux.Application;
using Xin.Libs.Results;
using Dapper;
using Microsoft.Data.Sqlite;

namespace Orux.Persistence.Sqlite;

internal sealed class SqliteWriteContext :
    ICommandTransaction, ICommitActions, ILedgerSynchronization, ITransactionPreview,
    IProjectionScope, IStorageStatistics
{
    public Result<T> ExecuteCommand<T>(
        Func<Result<T>> operation,
        CancellationToken cancellation,
        bool recoverable) =>
        Write(operation, recoverable, result => result.IsSuccess, cancellation);

    private readonly SqliteConnection db;

    internal SqliteWriteContext(SqliteConnection connection)
    {
        db = connection;
    }

    T IProjectionScope.Read<T>(Func<T> projection) => Read(projection);

    StoragePages IStorageStatistics.Read() => Read(() => new StoragePages(
        "SQLite",
        Scalar<long>("PRAGMA page_count"),
        Scalar<long>("PRAGMA freelist_count"),
        Scalar<long>("PRAGMA page_size"),
        Scalar<long>("PRAGMA max_page_count")));

    public object Sync { get; } = new();
    private HashSet<Action> committed = [];
    private HashSet<string> changed = [];
    public void Changed(string run) => changed.Add(run);
    public void AfterCommit(Action action) => committed.Add(action);

    private int projectionDepth;

    internal T Read<T>(Func<T> projection)
    {
        lock (Sync)
        {
            projectionDepth++;
            try
            {
                return projection();
            }
            finally
            {
                projectionDepth--;
            }
        }
    }

    // Reserve the writer while checking references. The ledger stays read-only and
    // disposing the reservation rolls it back without a commit after the file edit.
    internal T Guard<T>(Func<T> operation)
    {
        lock (Sync)
        {
            RequireWritable();
            if (current != null)
                throw new InvalidOperationException("Cannot nest a publication reservation.");
            using SqliteTransaction reservation = db.BeginTransaction(deferred: false);
            current = reservation;
            try
            {
                return Read(operation);
            }
            finally
            {
                current = null;
            }
        }
    }

    private void RequireWritable()
    {
        if (projectionDepth != 0)
            throw new InvalidOperationException("A query cannot write to the ledger.");
    }

    internal T Write<T>(Func<T> operation) => Write(operation, false);

    // Only for database-local changes or effects already covered by a durable journal.
    internal T WriteRecoverable<T>(Func<T> operation) => Write(operation, true);

    private T Write<T>(
        Func<T> operation,
        bool recoverable,
        Func<T, bool>? accept = null,
        CancellationToken cancellation = default)
    {
        T value;
        Action[] notifications;
        lock (Sync)
        {
            RequireWritable();
            if (current != null)
                throw new InvalidOperationException("Nested writes must share the transaction.");
            cancellation.ThrowIfCancellationRequested();
            using SqliteTransaction transaction = db.BeginTransaction();
            current = transaction;
            try
            {
                (value, bool accepted) = Apply(transaction, operation, recoverable, accept);
                if (!accepted)
                {
                    transaction.Rollback();
                    return value;
                }
                cancellation.ThrowIfCancellationRequested();
                notifications = [.. committed];
                transaction.Commit();
            }
            finally
            {
                current = null;
                committed.Clear();
                changed.Clear();
            }
        }
        // Hints only. The committed ledger remains authoritative across missed wakes.
        foreach (Action notify in notifications)
        {
            try
            {
                notify();
            }
            catch (Exception)
            {
                // A failed subscriber must not mask success or skip later subscribers.
            }
        }
        return value;
    }

    private (T Value, bool Accepted) Apply<T>(
        SqliteTransaction transaction,
        Func<T> operation,
        bool recoverable,
        Func<T, bool>? accept)
    {
        try
        {
            T value = operation();
            if (accept != null && !accept(value))
                return (value, false);
            foreach (string run in changed)
                SqliteRunMetadataStore.AdvanceRecordRevision(this, run);
            return (value, true);
        }
        catch (SqliteException error) when (recoverable)
        {
            try
            {
                transaction.Rollback();
            }
            catch (Exception rollback)
            {
                // A failed rollback cannot confirm the outcome, even for a local operation.
                throw new AggregateException(error, rollback);
            }
            throw new Orux.Application.Ports.WriteRolledBackException(error);
        }
    }

    private SqliteTransaction? current;
    internal List<T> Query<T>(string sql, object? parameters = null) =>
        db.Query<T>(sql, parameters, current).AsList();

    internal IEnumerable<T> Stream<T>(string sql, object? parameters = null) =>
        db.Query<T>(sql, parameters, current, buffered: false);

    internal int Execute(string sql, object? parameters = null)
    {
        RequireWritable();
        return db.Execute(sql, parameters, current);
    }

    internal T? Scalar<T>(string sql, object? parameters = null) =>
        db.ExecuteScalar<T>(sql, parameters, current);

    internal object? Scalar(string sql, object? parameters = null) =>
        db.ExecuteScalar(sql, parameters, current);

    public void Preview(Action action)
    {
        if (current == null)
            throw new InvalidOperationException("A preview requires a command transaction.");
        HashSet<Action> outerActions = committed;
        HashSet<string> outerChanges = changed;
        Execute("SAVEPOINT preview");
        try
        {
            committed = [];
            changed = [];
            action();
        }
        finally
        {
            committed = outerActions;
            changed = outerChanges;
            Execute("ROLLBACK TO preview; RELEASE preview");
        }
    }
}
