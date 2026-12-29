using static Orux.Application.Ledger.BrainInbox;

namespace Orux.Application.RunQueries;

/// <summary>Requests has observation data.</summary>
public sealed record HasObservationQuery(BrainReceipt Item)
    : IQuery<bool>;

internal sealed class HasObservationHandler(
    IPromiseReader promiseReader,
    IExperimentReviewsProjection Experiments)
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
