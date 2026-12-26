using static Orux.Persistence.Sqlite.BrainInbox;
using static Orux.Persistence.Sqlite.RunCommands;

namespace Orux.Persistence.Sqlite;

internal sealed class ReviewQueue(
    SqliteWriteContext writer,
    ExperimentCommands Experiments)
{
    // A queued review can still receive evidence until its first dispatch.
    // Once it starts, finish that report before consuming any new observation.

    private sealed record DueReview(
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
            writer.Promise.BrainPromises.QueueReviews(now, ReviewPrefix)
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
        writer.Write(
            () =>
            {
                foreach (DueReview item in due)
                    QueueReview(item, now);
                return due.Count;
            });
    }

    private void QueueReview(DueReview item, string now)
    {
        if (item.Observation != null)
            writer.Promise.BrainPromises.UpdateQueueReviewObservation(
                item.Observation,
                now,
                item.Id);
        bool initial = writer.Promise.BrainPromises.UpdateQueueReview(item.Id) == 1;
        if (!initial && !item.Reconsider)
            return;
        string reference = (initial ? ReviewPrefix : ReconsiderPrefix) + item.Id;
        writer.Brain.BrainInbox.InsertQueueReview(reference, item.Thread, item.Objective, now);
        if (Experiments.BackgroundExperiment(item.Version, item.Kind))
            Experiments.QueueExperiment(item.Origin, reference);
    }
}
