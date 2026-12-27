namespace Orux.Core.Storage;

/// <summary>Defines storage operations for budget waits.</summary>
public abstract class BudgetWaitsMap
{
    /// <summary>Inserts budget waits data for await allowance.</summary>
    public abstract int InsertAwaitAllowance(string run, string eventArg, long reset);
}
