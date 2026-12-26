namespace Orux.Application.WorkflowCommands;

internal sealed record SetReplyCommand(
    string Run,
    string Visit,
    string? Outcome)
    : ICommand<int>;

internal sealed class SetReplyHandler(LedgerBlockState ledger)
    : ICommandHandler<SetReplyCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(SetReplyCommand message, CancellationToken cancellation)
    {
        return Result<int>.Success(
            ledger.SetReplyCore(message.Run, message.Visit, message.Outcome));
    }
}
