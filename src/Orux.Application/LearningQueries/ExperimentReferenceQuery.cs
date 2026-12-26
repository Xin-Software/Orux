using Orux.Core;

namespace Orux.Application.LearningQueries;

internal sealed record ExperimentReferenceQuery(BrainReceipt Item) : IQuery<string?>;

internal sealed class ExperimentReferenceHandler(
    ExperimentReviews ledger) : IQueryHandler<ExperimentReferenceQuery, string?>
{
    /// <inheritdoc />
    public Result<string?> Handle(
        ExperimentReferenceQuery request,
        CancellationToken cancellation) =>
        Result<string?>.Success(ledger.ExperimentReference(request.Item));
}
