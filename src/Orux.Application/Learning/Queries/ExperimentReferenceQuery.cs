namespace Orux.Application.Learning.Queries;

/// <summary>Requests experiment reference data.</summary>
public sealed record ExperimentReferenceQuery(BrainReceipt Item) : IQuery<string?>;

internal sealed class ExperimentReferenceHandler(
    ExperimentReviewsReader ledger) : ISyncQueryHandler<ExperimentReferenceQuery, string?>
{
    /// <inheritdoc />
    public Result<string?> Handle(
        ExperimentReferenceQuery request,
        CancellationToken cancellation) =>
        Result<string?>.Success(ledger.ExperimentReference(request.Item));
}
