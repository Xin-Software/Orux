using Orux.Core;

namespace Orux.Application.Brain;

internal sealed class DecisionJournal(
    IBrainStore brainData,
    IMemoryStore memoryData,
    Catalog Catalog,
    CommitmentSettlement commitments,
    BrainInbox Inbox,
    IQueryBus queries)
{
    internal bool SaveDecision(BrainReceipt item, string decision)
    {
        Catalog.Secrets.Reject(decision);
        if (queries.Get<AmbiguousQuery, bool>(
            new(item.RunId!)).Require())
            throw new ApiError(409, "unsettled_action");
        brainData.SaveDecision(item.EventId, item.RunId, decision);
        if (Decision(item) != decision)
            throw new ApiError(409, "decision_conflict");
        return true;
    }

    internal string? Decision(BrainReceipt item) =>
        brainData.GetDecisionByRun(item.RunId);

    internal void CapacityChanged() =>
        brainData.MarkCapacityChanged();

    internal void ApplyCommitments(BrainReceipt pending, BrainDisposition disposition)
    {
        if (disposition.State == "handled" && Inbox.Remember(pending.EventId))
            memoryData.Save("local", pending.RunId!, pending.Text, 0);
        commitments.SettlePromise(pending, disposition);
    }
}
