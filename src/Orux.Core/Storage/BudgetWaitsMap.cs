namespace Orux.Core.Storage;

internal abstract class BudgetWaitsMap
{
    internal abstract int InsertAwaitAllowance(string run, string eventArg, long reset);
}
