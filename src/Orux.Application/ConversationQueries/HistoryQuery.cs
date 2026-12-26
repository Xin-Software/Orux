namespace Orux.Application.ConversationQueries;

internal sealed record HistoryQuery(string Owner, string Workflow, int Limit) : IQuery<object>;

internal sealed class HistoryHandler(
    LedgerExecutionRecords ledger) : IQueryHandler<HistoryQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(HistoryQuery request, CancellationToken cancellation) =>
        Result<object>.Success(ledger.ReadHistory(request.Owner, request.Workflow, request.Limit));
}
