namespace Orux.Application.WorkflowQueries;

internal sealed record CallableRevisionsQuery()
    : IQuery<List<string>>;

internal sealed class CallableRevisionsHandler(
    WorkflowTables workflowTables,
    LedgerStorage writer)
    : IQueryHandler<CallableRevisionsQuery, List<string>>
{
    /// <inheritdoc />
    public Result<List<string>> Handle(
        CallableRevisionsQuery message,
        CancellationToken cancellation)
    {
        lock (writer.Sync)
            return Result<List<string>>.Success(
                workflowTables.WorkflowRevisions.CallableRevisions());
    }
}
