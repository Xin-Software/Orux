namespace Orux.Application;

/// <summary>Owns the storage and transaction boundary for one application instance.</summary>
public interface ILedgerConnection : IDisposable, IProjectionScope, IStorageStatistics
{
    /// <summary>Gets the run projections for this ledger.</summary>
    IRunReader RunReader { get; }

    /// <summary>Gets scheduler projections for this ledger.</summary>
    IRunDispatchReader DispatchReader { get; }

    /// <summary>Gets the run store that participates in the command transaction.</summary>
    IRunStore RunStore { get; }

    /// <summary>Gets the aggregate stores that share this ledger.</summary>
    LedgerStorage Writer { get; }

    /// <summary>Gets the transaction boundary shared by all writers.</summary>
    ILedgerTransaction Transactions { get; }

    /// <summary>Checks ownership and prepares the ledger before dispatch starts.</summary>
    void Initialize(
        string? owner,
        Func<bool> indexLinks,
        Action<string> release,
        Func<int>? recover);
}
