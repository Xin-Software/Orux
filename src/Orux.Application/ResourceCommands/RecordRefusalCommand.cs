using Orux.Core;

namespace Orux.Application.ResourceCommands;

internal sealed record RecordRefusalCommand(
    string Run,
    string Reason,
    int Limit,
    int Requested,
    string Unit,
    long Remaining)
    : ICommand<int>;

internal sealed class RecordRefusalHandler(
    IExecutionStore executionStore,
    IExecutionChanges changes,
    Catalog catalog)
    : ISyncCommandHandler<RecordRefusalCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(RecordRefusalCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        int added = executionStore.TrySetReason(run, message.Reason);
        if (added != 0 && catalog.CurrentBlock.Value is { } block && block.Run == run)
            executionStore.RecordRefusal(
                run,
                block.Visit,
                message.Limit,
                message.Requested,
                message.Unit,
                message.Remaining);
        changes.Changed(run);
        return Result<int>.Success(added);
    }
}
