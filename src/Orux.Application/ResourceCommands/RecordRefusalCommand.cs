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
    ExecutionTables executionTables,
    LedgerStorage writer,
    Catalog catalog)
    : ICommandHandler<RecordRefusalCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(RecordRefusalCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        int added = executionTables.Runs.TrySetReason(run, message.Reason);
        if (added != 0 && catalog.CurrentBlock.Value is { } block && block.Run == run)
            executionTables.ActivityOccurrences.UpdateRecordRefusal(
                run,
                block.Visit,
                message.Limit,
                message.Requested,
                message.Unit,
                message.Remaining);
        writer.Changed(run);
        return Result<int>.Success(added);
    }
}
