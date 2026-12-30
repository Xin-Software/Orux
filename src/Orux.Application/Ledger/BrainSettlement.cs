using static Orux.Application.Ledger.BrainInbox;

namespace Orux.Application.Ledger;

internal sealed partial class BrainDispositionStore(
    IConversationReader conversationData)
{
    internal bool RetainEpisode(BrainReceipt item, Run run)
    {
        if (EventGrant(item.EventId) != null)
            return false;
        return conversationData.IsPinnedForRun(item.EventId, run.RunId);
    }
}
