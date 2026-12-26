using Orux.Core;

namespace Orux.Application.RunCommands;

internal sealed record SettleDecisionCommand(BrainReceipt Item, Run Run)
    : ICommand<int>;

internal sealed class SettleDecisionHandler(BrainTables brainTables)
    : ICommandHandler<SettleDecisionCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(SettleDecisionCommand message, CancellationToken cancellation)
    {
        return Result<int>.Success(brainTables.BrainInbox.UpdateSettleDecision(
            message.Item.EventId,
            message.Run.RunId));
    }
}
