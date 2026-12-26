using Dapper;
using Microsoft.Data.Sqlite;

namespace Orux.Persistence.Sqlite;

internal sealed class SqliteWriteContext : LedgerStorage
{
    private readonly SqliteConnection db;

    internal SqliteWriteContext(SqliteConnection connection)
    {
        db = connection;
        Brain = new(this);
        Checkpoint = new(this);
        Context = new(this);
        Conversation = new(this);
        Discovery = new(this);
        Dispatch = new(this);
        Document = new(this);
        Execution = new(this);
        Grant = new(this);
        Memory = new(this);
        Promise = new(this);
        Relationship = new(this);
        Session = new(this);
        Task = new(this);
        Usage = new(this);
        Workflow = new(this);
    }

    internal override SqliteBrainStore Brain { get; }
    internal override SqliteCheckpointStore Checkpoint { get; }
    internal override SqliteContextStore Context { get; }
    internal override SqliteConversationStore Conversation { get; }
    internal override SqliteDiscoveryStore Discovery { get; }
    internal override SqliteDispatchStore Dispatch { get; }
    internal override SqliteDocumentStore Document { get; }
    internal override SqliteExecutionStore Execution { get; }
    internal override SqliteGrantStore Grant { get; }
    internal override SqliteMemoryStore Memory { get; }
    internal override SqlitePromiseStore Promise { get; }
    internal override SqliteRelationshipStore Relationship { get; }
    internal override SqliteSessionStore Session { get; }
    internal override SqliteTaskStore Task { get; }
    internal override SqliteUsageStore Usage { get; }
    internal override SqliteWorkflowStore Workflow { get; }

    internal override object Sync { get; } = new();
    private readonly HashSet<Action> committed = [];
    private readonly HashSet<string> changed = [];
    internal override void Changed(string run) => changed.Add(run);
    internal override void AfterCommit(Action action) => committed.Add(action);

    internal T Write<T>(Func<T> operation) => Write(operation, false);

    // Only for database-local changes or effects already covered by a durable journal.
    internal T WriteRecoverable<T>(Func<T> operation) => Write(operation, true);

    internal T Write<T>(
        Func<T> operation,
        Func<T, bool> accept,
        CancellationToken cancellation,
        bool recoverable) =>
        Write(operation, recoverable, accept, cancellation);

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
                Execution.Runs.UpdateRecordRevision(run);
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
            throw new Orux.Core.WriteRolledBackException(error);
        }
    }

    private SqliteTransaction? current;
    internal List<T> Query<T>(string sql, object? parameters = null) =>
        db.Query<T>(sql, parameters, current).AsList();

    internal IEnumerable<T> Stream<T>(string sql, object? parameters = null) =>
        db.Query<T>(sql, parameters, current, buffered: false);

    internal int Execute(string sql, object? parameters = null) =>
        db.Execute(sql, parameters, current);

    internal T? Scalar<T>(string sql, object? parameters = null) =>
        db.ExecuteScalar<T>(sql, parameters, current);

    internal object? Scalar(string sql, object? parameters = null) =>
        db.ExecuteScalar(sql, parameters, current);

    internal override void Preview(Action action)
    {
        Execute("SAVEPOINT preview");
        action();
        Execute("ROLLBACK TO preview; RELEASE preview");
    }

    internal override object? PageCount => Scalar("PRAGMA page_count");
    internal override object? FreePages => Scalar("PRAGMA freelist_count");
    internal override object? PageSize => Scalar("PRAGMA page_size");
    internal override object? MaxPages => Scalar("PRAGMA max_page_count");
}
