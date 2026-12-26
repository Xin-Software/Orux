namespace Orux.Application.WorkflowQueries;

internal sealed record HistoryVersionsQuery(string Id)
    : IQuery<List<string>>;

internal sealed class HistoryVersionsHandler(
    WorkflowTables workflowTables,
    LedgerStorage writer)
    : IQueryHandler<HistoryVersionsQuery, List<string>>
{
    /// <inheritdoc />
    public Result<List<string>> Handle(HistoryVersionsQuery message, CancellationToken cancellation)
    {
        string id = message.Id;
        lock (writer.Sync)
            return Result<List<string>>.Success(workflowTables.WorkflowHistory.HistoryVersions(id));
    }
}
