
namespace Orux.Application.Ledger;

internal sealed partial class LedgerConversation
{

    internal void CommitCheckpoint(BrainReceipt item)
    {
        if (conversationData.GetExpectedByRun(item.RunId)
            is long expected && expected ==
            (conversationReader.CurrentCheckpoint(item)?.Revision
                ?? 0))
            SaveCheckpoint(item);
        conversationData.DiscardCheckpointDraft(item.RunId);
    }

    private void SaveCheckpoint(BrainReceipt item)
    {
        conversationData.SaveCheckpoint(item.EventId);
    }

    internal sealed record CheckpointNote(string EventId, string Body, long Revision);
}
