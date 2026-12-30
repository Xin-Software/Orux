using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed partial class ExecutionRecords(
    ICommandBus commands,
    IQueryBus queries,
    IResourceAccounting accounting) : IExecutionRecords
{
}
