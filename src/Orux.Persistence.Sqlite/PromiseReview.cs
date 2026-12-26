using static Orux.Persistence.Sqlite.ReviewQueue;
using Orux.Application;
using static Orux.Persistence.Sqlite.BrainInbox;
using static Orux.Persistence.Sqlite.SqliteRunLifecycle;

namespace Orux.Persistence.Sqlite;

internal sealed class ReviewQueue(
    SqliteWriteContext writer,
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
        _ = writer.Commands.Send<QueueReviewsCommand, int>(
            new QueueReviewsCommand(due, now)).Value;
    }

    internal void QueueReview(DueReview item, string now)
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

internal sealed record QueueReviewsCommand(
    List<DueReview> Due,
    string Now)
    : ICommand<int>;

internal sealed class QueueReviewsHandler(ReviewQueue ledger)
    : CommandHandler<QueueReviewsCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(QueueReviewsCommand message)
    {
        foreach (DueReview item in message.Due)
            ledger.QueueReview(item, message.Now);
        return message.Due.Count;
    }
}
