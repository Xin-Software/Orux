using Orux.Core;

namespace Orux.Application.LearningQueries;

/// <summary>Requests active predictions data.</summary>
public sealed record ActivePredictionsQuery(
    BrainReceipt Item,
    string? Subject) : IQuery<object[]>;

internal sealed class ActivePredictionsHandler(
    ExperimentReviews ledger) : IQueryHandler<ActivePredictionsQuery, object[]>
{
    /// <inheritdoc />
    public Result<object[]> Handle(
        ActivePredictionsQuery request,
        CancellationToken cancellation) =>
        Result<object[]>.Success(ledger.ActivePredictions(request.Item, request.Subject));
}
