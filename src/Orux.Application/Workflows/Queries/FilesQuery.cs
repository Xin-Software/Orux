namespace Orux.Application.Workflows.Queries;

/// <summary>Requests files.</summary>
public sealed record FilesQuery()
    : IQuery<List<WorkflowFileReference>>;

internal sealed class FilesHandler(
    IWorkflowReader workflowReader)
    : ISyncQueryHandler<FilesQuery, List<WorkflowFileReference>>
{
    /// <inheritdoc />
    public Result<List<WorkflowFileReference>> Handle(
        FilesQuery message,
        CancellationToken cancellation)
    {
        return Result<List<WorkflowFileReference>>.Success(
            workflowReader.Files());
    }
}
