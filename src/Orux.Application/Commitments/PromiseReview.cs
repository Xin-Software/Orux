using static Orux.Application.Brain.BrainInbox;
using static Orux.Application.RunManagement.RunDispatch;

namespace Orux.Application.Commitments;

internal sealed class ReviewQueue(
    IBrainStore brainData,
    ICommandBus commands,
    IPromiseStore promiseData,
    ExperimentReviews Experiments)
{
    // A queued review can still receive evidence until its first dispatch.
    // Once it starts, finish that report before consuming any new observation.

    internal sealed record DueReview(
        string Id,
        string Thread,
        string Objective,
        string? Observation,
        bool Reconsider,
        string Version,
        string? Kind,
        string Origin);

    // A deadline can prompt a report without proving or disproving the prediction.
    // Keep collecting evidence after delivery, without sending another report.
    internal void QueueReviews()
    {
        string now = Now();
        List<DueReview> due =
            promiseData.QueueReviews(now, ReviewPrefix)
                .Select(row => new DueReview(
                    row.Id,
                    row.Thread,
                    row.Objective,
                    row.Observation,
                    row.Reconsider,
                    row.Version,
                    row.Kind,
                    row.Event)).ToList();
        if (due.Count == 0)
            return;
        _ = commands.Send<QueueReviewsCommand, int>(
            new QueueReviewsCommand(due, now)).Require();
    }

    internal void QueueReview(DueReview item, string now)
    {
        bool initial = promiseData.QueueReview(item.Id, item.Observation, now);
        if (!initial && !item.Reconsider)
            return;
        string reference = (initial ? ReviewPrefix : ReconsiderPrefix) + item.Id;
        brainData.QueueReview(reference, item.Thread, item.Objective, now);
        if (Experiments.BackgroundExperiment(item.Version, item.Kind))
            Experiments.QueueExperiment(item.Origin, reference);
    }
}
