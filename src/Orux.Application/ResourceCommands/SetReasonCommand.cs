namespace Orux.Application.ResourceCommands;

internal sealed record SetReasonCommand(string Run, string Reason)
    : ICommand<int>;

internal sealed class SetReasonHandler(
    ExecutionTables executionTables,
    LedgerStorage writer)
    : ICommandHandler<SetReasonCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(SetReasonCommand message, CancellationToken cancellation)
    {
        int inserted = executionTables.Runs.TrySetReason(message.Run, message.Reason);
        if (inserted != 0)
            writer.Changed(message.Run);
        return Result<int>.Success(inserted);
    }
}
