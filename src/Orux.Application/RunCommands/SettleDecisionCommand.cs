namespace Orux.Application.RunCommands;

internal sealed record SettleDecisionCommand(BrainReceipt Item, Run Run)
    : ICommand<int>;

internal sealed class SettleDecisionHandler(IBrainStore brainStore)
    : ICommandHandler<SettleDecisionCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(SettleDecisionCommand message, CancellationToken cancellation)
    {
        return Result<int>.Success(brainStore.UpdateSettleDecision(
            message.Item.EventId,
            message.Run.RunId));
    }
}
