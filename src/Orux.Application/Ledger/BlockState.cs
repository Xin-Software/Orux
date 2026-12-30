using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed partial class BlockState(
    ICommandBus commands,
    IQueryBus queries,
    Catalog Catalog,
    EvidencePolicy evidencePolicy) : ICheckpoints, IBlockState
{
}
