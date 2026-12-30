namespace Orux.Application.Learning.Queries;

/// <summary>Requests active predictions data.</summary>
public sealed record ActivePredictionsQuery(
    BrainReceipt Item,
    string? Subject) : IQuery<ActivePrediction[]>;

internal sealed class ActivePredictionsHandler(
    ExperimentReviewsReader ledger) : ISyncQueryHandler<ActivePredictionsQuery, ActivePrediction[]>
{
    /// <inheritdoc />
    public Result<ActivePrediction[]> Handle(
        ActivePredictionsQuery request,
        CancellationToken cancellation) =>
        Result<ActivePrediction[]>.Success(ledger.ActivePredictions(request.Item, request.Subject));
}
