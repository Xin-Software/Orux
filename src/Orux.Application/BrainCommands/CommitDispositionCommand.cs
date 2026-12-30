using Orux.Core;
using static Orux.Application.Ledger.BrainInbox;

namespace Orux.Application.BrainCommands;

internal sealed record CommitDispositionCommand(
    BrainReceipt Pending,
    Run Run,
    BrainDisposition Disposition)
    : ICommand<bool>;

internal sealed class CommitDispositionHandler(
    IBrainStore brainStore,
    ConversationAttention Attention,
    LedgerConversation Conversation,
    ProcedureAuthorityReader authorityReader,
    DecisionJournal Journal,
    DiscoveryQueue discoveryQueue,
    BrainDispositionStore ledger)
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
        if (disposition.Reply is { } answer && ledger.RetainEpisode(pending, run))
            Attention.RecordEpisode(pending, answer, run.State == "completed");
        if (disposition.State == "handled" && disposition.Reply != null
            && config.Settings.HistoryLimit > 0 && IsOperatorEvent(pending.EventId))
            Attention.RecordDialogue(pending, run.WorkflowVersion);
        Conversation.CommitCheckpoint(pending);
        if (!authorityReader.ProcedureCommitted(run.RunId))
            Journal.ApplyCommitments(pending, disposition);
        if (disposition.State == "deferred")
            Attention.CheckOperatingLease(run.RunId);
        discoveryQueue.OfferExperience(pending, disposition);
        brainStore.ClearDecision(run.RunId);
        if (IsOperatorEvent(pending.EventId) && config.Active.SessionId == run.SessionId)
            brainStore.Save(config with { Failures = 0 });
        return Result<bool>.Success(true);
    }
}
