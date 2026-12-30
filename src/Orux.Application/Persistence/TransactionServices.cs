namespace Orux.Application.Persistence;

/// <summary>Tracks the execution projections affected by one transaction.</summary>
public interface IExecutionChanges
{
    /// <summary>Updates the record revision at commit.</summary>
    void Changed(string run);
    /// <summary>Includes the immediate parent.</summary>
    void ChildProjectionChanged(string run);
    /// <summary>Includes every ancestor.</summary>
    void DescendantProjectionChanged(string run);
    /// <summary>Includes the other runs waiting for the same session.</summary>
    void SessionQueueChanged(string run);
    /// <summary>Includes all runs that share the same budget.</summary>
    void SharedCallBudgetChanged(string run);
}

/// <summary>Defers notifications until the writer commits and releases its lock.</summary>
public interface ICommitActions
{
    /// <summary>Discards the callback if the command fails.</summary>
    void AfterCommit(Action action);
}

/// <summary>Keeps all projections in a synchronous query on one consistent snapshot.</summary>
public interface IProjectionScope
{
    /// <summary>Runs a complete read operation on this connection.</summary>
    T Read<T>(Func<T> projection);
}

/// <summary>Describes the storage pressure for the current installation.</summary>
public sealed record StoragePages(
    string Source, long AllocatedPages, long ReusablePages, long PageBytes, long MaximumPages);

/// <summary>Reads the current storage allocation and limits.</summary>
public interface IStorageStatistics
{
    /// <summary>Returns the storage counters together.</summary>
    StoragePages Read();
}

internal static class BudgetLookup
{
    internal static string BudgetRoot(this IInvocationReader reader, string run) =>
        reader.FindBudgetRoot(run) ?? run;
}

/// <summary>Serializes operations that must hold the ledger lock across several calls.</summary>
public interface ILedgerSynchronization
{
    /// <summary>Gets the lock shared with the transaction owner.</summary>
    object Sync { get; }
}

/// <summary>Checks proposed changes in a savepoint inside a command.</summary>
public interface ITransactionPreview
{
    /// <summary>Runs the checks and discards their database changes.</summary>
    void Preview(Action action);
}
