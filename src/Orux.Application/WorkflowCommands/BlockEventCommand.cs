namespace Orux.Application.WorkflowCommands;

internal sealed record BlockEventCommand(
    string Run,
    string Visit,
    string Type,
    object Data)
    : ICommand<int>;

internal sealed class BlockEventHandler(
    LedgerExecutionRecords records,
    IExecutionChanges changes)
    : ISyncCommandHandler<BlockEventCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(BlockEventCommand message, CancellationToken cancellation)
    {
        records.RecordOccurrenceSemantics(
            message.Run,
            message.Visit,
            message.Type,
            message.Data);
        changes.Changed(message.Run);
        return Result<int>.Success(0);
    }
}
