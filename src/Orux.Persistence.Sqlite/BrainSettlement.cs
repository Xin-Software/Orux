using Orux.Core;
using static Orux.Persistence.Sqlite.BrainConfiguration;
using static Orux.Persistence.Sqlite.BrainInbox;

namespace Orux.Persistence.Sqlite;

internal sealed partial class DispositionCommands(
    SqliteWriteContext writer,
    AttentionCommands Attention,
    SqliteConversation Conversation,
    DiscoveryCommands Discovery,
    ProcedureCommands Procedures,
    DecisionJournal Journal)
{
    // Only a workflow that explicitly checkpoints a handled decision opts into fallback.
    internal bool CommitDisposition(BrainReceipt pending, Run run, BrainDisposition disposition) =>
        writer.Write(
            () =>
            {
                writer.Brain.BrainInbox.UpdateCommitDisposition(
                    disposition.State,
                    disposition.Reply,
                    disposition.Reason,
                    disposition.Wake,
                    pending.EventId);
                BrainConfig config = writer.Brain.RequireBrain();
                if (disposition.Reply is { } answer && RetainEpisode(pending, run))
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
                writer.Brain.BrainOrigins.DeleteCommitDisposition(run.RunId);
                if (IsOperatorEvent(pending.EventId) && config.Active.SessionId == run.SessionId)
                    writer.Brain.StoreBrain(config with { Failures = 0 });
                return true;
            });

    private bool RetainEpisode(BrainReceipt item, Run run)
    {
        if (EventGrant(item.EventId) != null)
            return false;
        return writer.Conversation.FocusPins.ReadRetainEpisode(item.EventId, run.RunId) != null;
    }
}
