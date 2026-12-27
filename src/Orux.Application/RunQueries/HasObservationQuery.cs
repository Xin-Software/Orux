using Orux.Core;
using static Orux.Application.Ledger.BrainInbox;

namespace Orux.Application.RunQueries;

/// <summary>Requests has observation data.</summary>
public sealed record HasObservationQuery(BrainReceipt Item)
    : IQuery<bool>;

internal sealed class HasObservationHandler(
    PromiseTables promiseTables,
    LedgerStorage writer,
    ExperimentReviews Experiments)
    : IQueryHandler<HasObservationQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(HasObservationQuery message, CancellationToken cancellation)
    {
        BrainReceipt item = message.Item;
        lock (writer.Sync)
        {
            string key = Experiments.ExperimentReference(item) ?? item.EventId;
            return Result<bool>.Success(IsReview(key)
                && promiseTables.BrainPromises.GetObservationById(ReviewId(key)) is string);
        }
    }
}
