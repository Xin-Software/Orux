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
    internal static string BudgetRoot(this IExecutionReader reader, string run) =>
        reader.FindBudgetRoot(run) ?? run;
}
