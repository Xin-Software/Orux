using static Orux.Application.Ledger.BrainInbox;

namespace Orux.Application.Ledger;

internal sealed partial class BrainDispositionStore(
    LedgerSession writer)
{
    internal bool RetainEpisode(BrainReceipt item, Run run)
    {
        if (EventGrant(item.EventId) != null)
            return false;
        return writer.Conversation.ReadRetainEpisode(item.EventId, run.RunId) != null;
    }
}
