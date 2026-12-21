using Microsoft.Data.Sqlite;

namespace Orux.Persistence.Sqlite;

internal sealed class SqliteWriteContext(SqliteConnection db)
{
    internal object Sync { get; } = new();
    private readonly HashSet<Action> committed = [];
    private readonly HashSet<string> changed = [];
    internal void Changed(string run) => changed.Add(run);
    // Only direct parents project child status/result. Descendant interactions and inclusive
    // usage are separate projections and explicitly invalidate their ancestor subscribers.
    internal void ChildProjectionChanged(string run)
    {
        Changed(run);
        foreach (string parent in Rows(
            "SELECT parent FROM invocations WHERE child=$0",
            r => r.GetString(0),
            run
        ))
            Changed(parent);
    }
    internal void DescendantProjectionChanged(string run)
    {
        Changed(run);
        foreach (string ancestor in Rows(
            "SELECT ancestor FROM run_lineage WHERE child=$0",
            r => r.GetString(0),
            run
        ))
            Changed(ancestor);
    }
    // A session page can already be watching a later queued run.
    internal void SessionQueueChanged(string run)
    {
        foreach (string waiting in Rows(
            "SELECT id FROM runs WHERE session=(SELECT session FROM runs WHERE id=$0) "
                + "AND state='queued'",
            r => r.GetString(0),
            run
        ))
            Changed(waiting);
    }

    internal string BudgetRoot(string run) =>
        Scalar(
            """
            WITH RECURSIVE chain(id) AS (
                SELECT $0 UNION ALL SELECT parent FROM invocations JOIN chain ON child=id
            )
            SELECT id FROM chain WHERE NOT EXISTS(SELECT 1 FROM invocations WHERE child=id)
            """,
            run
        ) as string ?? run;

    internal void SharedCallBudgetChanged(string run)
    {
        // execution/metrics exposes root-budget remaining calls even on sibling executions.
        string root = BudgetRoot(run);
        Changed(root);
        Changed(run);
        foreach (string member in Rows(
            "SELECT child FROM run_lineage WHERE ancestor=$0",
            r => r.GetString(0),
            root
        ))
            Changed(member);
    }
    internal void AfterCommit(Action action) => committed.Add(action);

    internal T Write<T>(Func<T> operation)
    {
        T value;
        Action[] notifications;
        lock (Sync)
        {
            if (current != null)
                throw new InvalidOperationException("Nested writes must share the transaction.");
            using SqliteTransaction transaction = db.BeginTransaction();
            current = transaction;
            try
            {
                value = operation();
                foreach (string run in changed)
                    Exec("UPDATE runs SET record_revision=record_revision+1 WHERE id=$0", run);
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

    private SqliteTransaction? current;
    private SqliteCommand Command(string sql, object?[] args)
    {
        SqliteCommand command = db.CreateCommand();
        command.Transaction = current;
        command.CommandText = sql;
        for (int i = 0; i < args.Length; ++i)
            command.Parameters.AddWithValue("$" + i, args[i] ?? DBNull.Value);
        return command;
    }

    internal List<T> Rows<T>(string sql, Func<SqliteDataReader, T> read, params object?[] args)
        => ReadRows(sql, read, args).ToList();

    internal IEnumerable<T> ReadRows<T>(
        string sql,
        Func<SqliteDataReader, T> read,
        params object?[] args
    )
    {
        using SqliteCommand command = Command(sql, args);
        using SqliteDataReader reader = command.ExecuteReader();
        while (reader.Read())
            yield return read(reader);
    }

    internal int Exec(string sql, params object?[] args)
    {
        using SqliteCommand command = Command(sql, args);
        return command.ExecuteNonQuery();
    }

    internal object? Scalar(string sql, params object?[] args)
    {
        using SqliteCommand command = Command(sql, args);
        return command.ExecuteScalar();
    }

}
