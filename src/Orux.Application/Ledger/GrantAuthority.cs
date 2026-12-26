using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed partial class GrantAuthority(
    LedgerSession writer,
    Func<BrainPolicy> getPolicy,
    Catalog Catalog,
    Func<LedgerToolOperations> getTools)
{
    private BrainPolicy Policy => getPolicy();
    internal LedgerToolOperations Tools => getTools();
}
