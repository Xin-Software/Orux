using static Orux.Application.Ledger.BrainConfiguration;
using static Orux.Application.Ledger.BrainInbox;

namespace Orux.Application.RunCommands;

internal sealed record RejectBrainEventCommand(
    string? Id,
    string Reason,
    bool Retry)
    : ICommand<int>;

internal sealed class RejectBrainEventHandler(
    BrainStore brainStore,
    Settlement ledger)
    : ICommandHandler<RejectBrainEventCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(RejectBrainEventCommand message, CancellationToken cancellation)
    {
        string? id = message.Id;
        string reason = message.Reason;
        id ??= brainStore.BrainInbox.ReadRejectBrainEventEvent() as string
                ?? brainStore.BrainInbox.ReadRejectBrainEvent() as string;
        if (id == null)
            return Result<int>.Success(0);
        bool uncertain = message.Retry && reason is "interrupted" or "uncertain";
        bool checkpoint = brainStore.BrainOrigins.ReadRejectBrainEvent(id) != null;
        if (message.Retry && !uncertain && !checkpoint && ledger.RetryReview(id, reason))
            return Result<int>.Success(1);
        if (brainStore.BrainInbox.UpdateRejectBrainEvent(
                uncertain ? "uncertain" : "failed",
                reason,
                id) == 0)
            return Result<int>.Success(0);
        BrainConfig config = brainStore.RequireBrain();
        if (!IsOperatorEvent(id))
            return Result<int>.Success(0);
        int failures = config.Failures + 1;
        return Result<int>.Success(brainStore.StoreBrain(
            config with
            {
                Failures = failures,
                Enabled = config.Enabled && failures < 3 && !uncertain,
            }));
    }
}
