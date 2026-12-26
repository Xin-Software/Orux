using Orux.Core;
using static Orux.Application.Ledger.BeliefRevision;
using static Orux.Application.Ledger.BrainInbox;

namespace Orux.Application.Ledger;

internal sealed class ActivationContext(
    LedgerSession writer,
    ExperimentReviews Experiments)
{
    internal string StimulusKind(BrainReceipt item)
    {
        if (Experiments.ExperimentReference(item) != null)
            return "prediction";
        if (IsLearning(item.EventId))
            return "consolidation";
        if (IsReview(item.EventId))
        {
            lock (writer.Sync)
                if (writer.Promise.BrainPromises.ReadStimulusKind(ReviewId(item.EventId)) is string)
                    return "prediction";
        }
        return IsOperatorEvent(item.EventId) ? "operator" : "followup";
    }
}
