using static Orux.Application.Brain.BrainInbox;

namespace Orux.Application.Runs.Commands;

internal sealed record RejectBrainEventCommand(
    string? Id,
    string Reason,
    bool Retry)
    : ICommand<int>;

internal sealed class RejectBrainEventHandler(
    IBrainStore brainStore,
    Settlement ledger)
    : ISyncCommandHandler<RejectBrainEventCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(RejectBrainEventCommand message, CancellationToken cancellation)
    {
        string? id = message.Id;
        string reason = message.Reason;
        id ??= brainStore.ReadFailedEvent()
                ?? brainStore.ReadCurrentEvent();
        if (id == null)
            return Result<int>.Success(0);
        bool uncertain = message.Retry && reason is "interrupted" or "uncertain";
        bool checkpoint = brainStore.HasDecisionCheckpoint(id);
        if (message.Retry && !uncertain && !checkpoint && ledger.RetryReview(id, reason))
            return Result<int>.Success(1);
        if (!brainStore.RejectEvent(
                uncertain ? "uncertain" : "failed",
                reason,
                id))
            return Result<int>.Success(0);
        BrainConfig config = brainStore.RequireBrain();
        if (!IsOperatorEvent(id))
            return Result<int>.Success(0);
        BrainHealth health = new BrainHealth(config.Enabled, config.Failures).Reject(uncertain);
        return Result<int>.Success(brainStore.Save(
            config with { Failures = health.Failures, Enabled = health.Enabled }));
    }
}
