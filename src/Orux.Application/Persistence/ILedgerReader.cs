namespace Orux.Application.Persistence;

/// <summary>Provides a consistent read scope and ledger statistics without a writer.</summary>
public interface ILedgerReader
{
    /// <summary>Gets the shared lock for a projection spanning several reads.</summary>
    object Sync { get; }
    /// <summary>Gets the allocated page count.</summary>
    long PageCount { get; }
    /// <summary>Gets the reusable page count.</summary>
    long FreePages { get; }
    /// <summary>Gets the page size in bytes.</summary>
    long PageSize { get; }
    /// <summary>Gets the page limit.</summary>
    long MaxPages { get; }
    /// <summary>Finds the root of a shared budget.</summary>
    string BudgetRoot(string run);
}
