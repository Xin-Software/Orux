namespace Orux.Application.WorkflowQueries;

internal sealed record FilesQuery()
    : IQuery<List<WorkflowFileReference>>;

internal sealed class FilesHandler(
    IWorkflowReader workflowReader,
    ILedgerReader ledgerReader)
    : ISyncQueryHandler<FilesQuery, List<WorkflowFileReference>>
{
    /// <inheritdoc />
    public Result<List<WorkflowFileReference>> Handle(
        FilesQuery message,
        CancellationToken cancellation)
    {
        lock (ledgerReader.Sync)
            return Result<List<WorkflowFileReference>>.Success(
                workflowReader.Files());
    }
}
