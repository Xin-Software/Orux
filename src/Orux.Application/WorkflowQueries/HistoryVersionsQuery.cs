namespace Orux.Application.WorkflowQueries;

internal sealed record HistoryVersionsQuery(string Id)
    : IQuery<List<string>>;

internal sealed class HistoryVersionsHandler(
    IWorkflowReader workflowReader,
    ILedgerReader ledgerReader)
    : ISyncQueryHandler<HistoryVersionsQuery, List<string>>
{
    /// <inheritdoc />
    public Result<List<string>> Handle(HistoryVersionsQuery message, CancellationToken cancellation)
    {
        string id = message.Id;
        lock (ledgerReader.Sync)
            return Result<List<string>>.Success(workflowReader.HistoryVersions(id));
    }
}
