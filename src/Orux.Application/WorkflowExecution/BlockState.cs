using Orux.Core;

namespace Orux.Application.WorkflowExecution;

internal sealed partial class BlockState(
    ICommandBus commands,
    IQueryBus queries,
    Catalog Catalog,
    EvidencePolicy evidencePolicy) : ICheckpoints, IBlockState
{
}
