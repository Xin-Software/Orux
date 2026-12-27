namespace Orux.Application.WorkflowQueries;

internal sealed record CallableRevisionsQuery()
    : IQuery<List<string>>;

internal sealed class CallableRevisionsHandler(
    IWorkflowReader workflowReader,
    ILedgerReader ledgerReader)
    : ISyncQueryHandler<CallableRevisionsQuery, List<string>>
{
    /// <inheritdoc />
    public Result<List<string>> Handle(
        CallableRevisionsQuery message,
        CancellationToken cancellation)
    {
        lock (ledgerReader.Sync)
            return Result<List<string>>.Success(
                workflowReader.CallableRevisions());
    }
}
