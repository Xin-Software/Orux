using Orux.Core;

namespace Orux.Application.Ledger;

/// <summary>Provides grant authority operations.</summary>
public sealed partial class GrantAuthority
{
    private readonly LedgerSession writer;
    private readonly Func<BrainPolicy> getPolicy;
    private readonly Catalog Catalog;
    private readonly Func<LedgerToolOperations> getTools;

    internal GrantAuthority(
        LedgerSession writer,
        Func<BrainPolicy> getPolicy,
        Catalog Catalog,
        Func<LedgerToolOperations> getTools)
    {
        this.writer = writer;
        this.getPolicy = getPolicy;
        this.Catalog = Catalog;
        this.getTools = getTools;
    }

    private BrainPolicy Policy => getPolicy();
    internal LedgerToolOperations Tools => getTools();
}
