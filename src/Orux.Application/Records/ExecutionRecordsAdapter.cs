namespace Orux.Application.Records;

internal sealed partial class ExecutionRecords(
    ICommandBus commands,
    IQueryBus queries) : IExecutionRecords
{
}
