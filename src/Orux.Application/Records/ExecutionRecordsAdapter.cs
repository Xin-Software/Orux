using Orux.Core;

namespace Orux.Application.Records;

internal sealed partial class ExecutionRecords(
    ICommandBus commands,
    IQueryBus queries,
    IResourceAccounting accounting) : IExecutionRecords
{
}
