namespace Orux.Application.Workflows.Commands;

internal sealed record SetReplyCommand(
    string Run,
    string Visit,
    string? Outcome)
    : ICommand<int>;

internal sealed class SetReplyHandler(BlockMutations blockMutations)
    : ISyncCommandHandler<SetReplyCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(SetReplyCommand message, CancellationToken cancellation)
    {
        return Result<int>.Success(
            blockMutations.SetReplyCore(message.Run, message.Visit, message.Outcome));
    }
}
