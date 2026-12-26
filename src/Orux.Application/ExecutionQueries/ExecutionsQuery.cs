using Orux.Core;

namespace Orux.Application.ExecutionQueries;

internal sealed record ExecutionsQuery(
    string Owner,
    string? After = null,
    int Limit = 50,
    string? Workflow = null,
    string? Status = null) : IQuery<RecordPage<ExecutionRecord>>;

internal sealed class ExecutionsHandler(
    LedgerExecutionRecords ledger) : IQueryHandler<ExecutionsQuery, RecordPage<ExecutionRecord>>
{
    /// <inheritdoc />
    public Result<RecordPage<ExecutionRecord>> Handle(
        ExecutionsQuery request,
        CancellationToken cancellation) =>
        Result<RecordPage<ExecutionRecord>>.Success(ledger.ReadExecutions(
            request.Owner,
            request.After,
            request.Limit,
            request.Workflow,
            request.Status));
}
