using Orux.Core;
using static Orux.Application.Brain.BrainInbox;

namespace Orux.Application.Conversations;

internal sealed class ConversationSettlement(
    IConversationReader conversationData,
    AttentionCapacity capacity,
    DialogueRecording dialogue,
    WorkCheckpoints checkpoints)
{
    internal void Settle(
        BrainReceipt pending, Run run, BrainDisposition disposition, int historyLimit)
    {
        if (disposition.Reply is { } answer)
        {
            if (EventGrant(pending.EventId) == null
                && conversationData.IsPinnedForRun(pending.EventId, run.RunId))
                capacity.RecordEpisode(pending, answer, run.State == "completed");
            if (disposition.State == "handled" && historyLimit > 0
                && IsOperatorEvent(pending.EventId))
                dialogue.RecordDialogue(pending, run.WorkflowVersion);
        }
        checkpoints.CommitCheckpoint(pending);
    }
}
