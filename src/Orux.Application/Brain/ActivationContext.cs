using static Orux.Application.Learning.BeliefRevision;
using static Orux.Application.Brain.BrainInbox;

namespace Orux.Application.Brain;

internal sealed class ActivationContext(
    IPromiseReader promises,
    ExperimentReviewsReader Experiments)
{
    internal string StimulusKind(BrainReceipt item)
    {
        if (Experiments.ExperimentReference(item) != null)
            return "prediction";
        if (IsLearning(item.EventId))
            return "consolidation";
        if (IsReview(item.EventId))
        {
            if (promises.ReadStimulusKind(ReviewId(item.EventId)) is string)
                return "prediction";
        }
        return IsOperatorEvent(item.EventId) ? "operator" : "followup";
    }
}
