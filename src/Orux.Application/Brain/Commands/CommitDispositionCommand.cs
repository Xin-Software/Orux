using static Orux.Application.Brain.BrainInbox;

namespace Orux.Application.Brain.Commands;

internal sealed record CommitDispositionCommand(
    BrainReceipt Pending,
    Run Run,
    BrainDisposition Disposition)
    : ICommand<bool>;

internal sealed class CommitDispositionHandler(
    IBrainStore brainStore,
    ConversationSettlement conversation,
    OperatingAllowance allowance,
    ProcedureAuthorityReader authorityReader,
    DecisionJournal Journal,
    DiscoveryQueue discoveryQueue)
    : ISyncCommandHandler<CommitDispositionCommand, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(CommitDispositionCommand message, CancellationToken cancellation)
    {
        BrainReceipt pending = message.Pending;
        Run run = message.Run;
        BrainDisposition disposition = message.Disposition;
        brainStore.CommitDisposition(
            disposition.State,
            disposition.Reply,
            disposition.Reason,
            disposition.Wake,
            pending.EventId);
        BrainConfig config = brainStore.RequireBrain();
        conversation.Settle(pending, run, disposition, config.Settings.HistoryLimit);
        if (!authorityReader.ProcedureCommitted(run.RunId))
            Journal.ApplyCommitments(pending, disposition);
        if (disposition.State == "deferred")
            allowance.CheckOperatingLease(run.RunId);
        discoveryQueue.OfferExperience(pending, disposition, config.Settings);
        brainStore.ClearDecision(run.RunId);
        if (IsOperatorEvent(pending.EventId) && config.Active.SessionId == run.SessionId)
            brainStore.Save(config with { Failures = 0 });
        return Result<bool>.Success(true);
    }
}
