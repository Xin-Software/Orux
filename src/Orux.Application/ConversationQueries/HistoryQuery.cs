namespace Orux.Application.ConversationQueries;

internal sealed record HistoryQuery(string Owner, string Workflow, int Limit) : IQuery<object>;

internal sealed class HistoryHandler(
    LedgerExecutionRecords ledger) : ISyncQueryHandler<HistoryQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(HistoryQuery request, CancellationToken cancellation) =>
        Result<object>.Success(ledger.ReadHistory(request.Owner, request.Workflow, request.Limit));
}
