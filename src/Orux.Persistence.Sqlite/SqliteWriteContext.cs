using Dapper;
using Microsoft.Data.Sqlite;

namespace Orux.Persistence.Sqlite;

internal sealed partial class SqliteWriteContext
{
    private readonly SqliteConnection db;

    internal SqliteWriteContext(SqliteConnection connection, Orux.Core.Catalog? catalog = null)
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
        Session = new(this, catalog ?? new());
        Task = new(this);
        Usage = new(this);
        Workflow = new(this);
    }

    internal BrainStore Brain { get; }
    internal CheckpointStore Checkpoint { get; }
    internal ContextStore Context { get; }
    internal ConversationStore Conversation { get; }
    internal DiscoveryStore Discovery { get; }
    internal DispatchStore Dispatch { get; }
    internal DocumentStore Document { get; }
    internal ExecutionStore Execution { get; }
    internal GrantStore Grant { get; }
    internal MemoryStore Memory { get; }
    internal PromiseStore Promise { get; }
    internal RelationshipStore Relationship { get; }
    internal SessionStore Session { get; }
    internal TaskStore Task { get; }
    internal UsageStore Usage { get; }
    internal WorkflowStore Workflow { get; }

    internal object Sync { get; } = new();
    private readonly HashSet<Action> committed = [];
    private readonly HashSet<string> changed = [];
    internal void Changed(string run) => changed.Add(run);
    // Only direct parents project child status/result. Descendant interactions and inclusive
    // usage are separate projections and explicitly invalidate their ancestor subscribers.
    internal void ChildProjectionChanged(string run)
    {
        Changed(run);
        foreach (string parent in Execution.Invocations.ChildProjectionChanged(run))
            Changed(parent);
    }
    internal void DescendantProjectionChanged(string run)
    {
        Changed(run);
        foreach (string ancestor in Execution.Invocations.DescendantProjectionChanged(run))
            Changed(ancestor);
    }
    // A session page can already be watching a later queued run.
    internal void SessionQueueChanged(string run)
    {
        foreach (string waiting in Execution.Runs.SessionQueueChanged(run))
            Changed(waiting);
    }

    internal string BudgetRoot(string run) =>
        Execution.Invocations.ReadBudgetRoot(run) as string ?? run;

    internal void SharedCallBudgetChanged(string run)
    {
        // execution/metrics exposes root-budget remaining calls even on sibling executions.
        string root = BudgetRoot(run);
        Changed(root);
        Changed(run);
        foreach (string member in Execution.Invocations.SharedCallBudgetChanged(root))
            Changed(member);
    }
    internal void AfterCommit(Action action) => committed.Add(action);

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
}
