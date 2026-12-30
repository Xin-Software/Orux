namespace Orux.Application.Runs.Commands;

internal sealed record SettleDecisionCommand(BrainReceipt Item, Run Run)
    : ICommand<int>;

internal sealed class SettleDecisionHandler(IBrainStore brainStore)
    : ISyncCommandHandler<SettleDecisionCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(SettleDecisionCommand message, CancellationToken cancellation)
    {
        return Result<int>.Success(brainStore.SettleDecision(
            message.Item.EventId,
            message.Run.RunId));
    }
}
