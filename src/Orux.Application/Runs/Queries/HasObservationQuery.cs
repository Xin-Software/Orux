using static Orux.Application.Brain.BrainInbox;

namespace Orux.Application.Runs.Queries;

/// <summary>Requests has observation data.</summary>
public sealed record HasObservationQuery(BrainReceipt Item)
    : IQuery<bool>;

internal sealed class HasObservationHandler(
    IPromiseReader promiseReader,
    ExperimentReviewsReader Experiments)
    : ISyncQueryHandler<HasObservationQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(HasObservationQuery message, CancellationToken cancellation)
    {
        BrainReceipt item = message.Item;
        string key = Experiments.ExperimentReference(item) ?? item.EventId;
        return Result<bool>.Success(IsReview(key)
            && promiseReader.GetObservationById(ReviewId(key)) is string);
    }
}
