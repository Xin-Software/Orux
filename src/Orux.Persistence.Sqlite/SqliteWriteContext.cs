using Xin.Libs.Results;
using Dapper;
using Microsoft.Data.Sqlite;

namespace Orux.Persistence.Sqlite;

internal sealed class SqliteWriteContext : LedgerStorage
{
    public override Result<T> ExecuteCommand<T>(
        Func<Result<T>> operation,
        CancellationToken cancellation,
        bool recoverable) =>
        Write(operation, recoverable, result => result.IsSuccess, cancellation);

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

    public override SqliteBrainStore Brain { get; }
    public override SqliteCheckpointStore Checkpoint { get; }
    public override SqliteContextStore Context { get; }
    public override SqliteConversationStore Conversation { get; }
    public override SqliteDiscoveryStore Discovery { get; }
    public override SqliteDispatchStore Dispatch { get; }
    public override SqliteDocumentStore Document { get; }
    public override SqliteExecutionStore Execution { get; }
    public override SqliteGrantStore Grant { get; }
    public override SqliteMemoryStore Memory { get; }
    public override SqlitePromiseStore Promise { get; }
    public override SqliteRelationshipStore Relationship { get; }
    public override SqliteSessionStore Session { get; }
    public override SqliteTaskStore Task { get; }
    public override SqliteUsageStore Usage { get; }
    public override SqliteWorkflowStore Workflow { get; }

    public override object Sync { get; } = new();
    private readonly HashSet<Action> committed = [];
    private readonly HashSet<string> changed = [];
    public override void Changed(string run) => changed.Add(run);
    public override void AfterCommit(Action action) => committed.Add(action);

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
                Execution.AdvanceRecordRevision(run);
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

    public override void Preview(Action action)
    {
        Execute("SAVEPOINT preview");
        action();
        Execute("ROLLBACK TO preview; RELEASE preview");
    }
}
