using Orux.Core.Messaging;

namespace Orux.Core.Storage;

/// <summary>Owns the storage and transaction boundary for one application instance.</summary>
public interface ILedgerConnection : IDisposable
{
    /// <summary>Gets the connected table groups.</summary>
    LedgerStorage Writer { get; }

    /// <summary>Gets the transaction boundary shared by all writers.</summary>
    IUnitOfWork Transactions { get; }

    /// <summary>Checks ownership and prepares the ledger before dispatch starts.</summary>
    void Initialize(
        string? owner,
        Func<bool> indexLinks,
        Action<string> release,
        Func<int>? recover);
}
