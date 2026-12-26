using Orux.Core;
using static Orux.Application.Ledger.BrainConfiguration;
using static Orux.Application.Ledger.BrainInbox;

namespace Orux.Application.BrainCommands;

internal sealed record CommitDispositionCommand(
    BrainReceipt Pending,
    Run Run,
    BrainDisposition Disposition)
    : ICommand<bool>;

internal sealed class CommitDispositionHandler(
    BrainStore brainStore,
    ConversationAttention Attention,
    LedgerConversation Conversation,
    ProcedureAuthority Procedures,
    DecisionJournal Journal,
    DiscoveryCycle Discovery,
    BrainDispositionStore ledger)
    : ICommandHandler<CommitDispositionCommand, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(CommitDispositionCommand message, CancellationToken cancellation)
    {
        BrainReceipt pending = message.Pending;
        Run run = message.Run;
        BrainDisposition disposition = message.Disposition;
        brainStore.BrainInbox.UpdateCommitDisposition(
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
        if (!Procedures.ProcedureCommitted(run.RunId))
            Journal.ApplyCommitments(pending, disposition);
        if (disposition.State == "deferred")
            Attention.CheckOperatingLease(run.RunId);
        Discovery.OfferExperience(pending, disposition);
        brainStore.BrainOrigins.DeleteCommitDisposition(run.RunId);
        if (IsOperatorEvent(pending.EventId) && config.Active.SessionId == run.SessionId)
            brainStore.StoreBrain(config with { Failures = 0 });
        return Result<bool>.Success(true);
    }
}
