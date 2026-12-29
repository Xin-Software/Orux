namespace Orux.Application.WorkflowQueries;

internal sealed record DraftIdsQuery()
    : IQuery<List<string>>;

internal sealed class DraftIdsHandler(
    IWorkflowReader workflowReader)
    : ISyncQueryHandler<DraftIdsQuery, List<string>>
{
    /// <inheritdoc />
    public Result<List<string>> Handle(DraftIdsQuery message, CancellationToken cancellation)
    {
        return Result<List<string>>.Success(workflowReader.DraftIds());
    }
}
