namespace Orux.Application.Workflows.Queries;

/// <summary>Requests history versions.</summary>
public sealed record HistoryVersionsQuery(string Id)
    : IQuery<List<string>>;

internal sealed class HistoryVersionsHandler(
    IWorkflowReader workflowReader)
    : ISyncQueryHandler<HistoryVersionsQuery, List<string>>
{
    /// <inheritdoc />
    public Result<List<string>> Handle(HistoryVersionsQuery message, CancellationToken cancellation)
    {
        string id = message.Id;
        return Result<List<string>>.Success(workflowReader.HistoryVersions(id));
    }
}
