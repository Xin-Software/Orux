namespace Orux.Application.Learning.Commands;

/// <summary>Requests the checkpoint decision operation.</summary>
public sealed record CheckpointDecisionCommand(
    BrainReceipt Item,
    string Decision)
    : ICommand<bool>;

internal sealed class CheckpointDecisionHandler(DecisionJournal ledger)
    : ISyncCommandHandler<CheckpointDecisionCommand, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(CheckpointDecisionCommand message, CancellationToken cancellation)
    {
        return Result<bool>.Success(ledger.SaveDecision(message.Item, message.Decision));
    }
}
