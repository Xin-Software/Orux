using Orux.Core;

namespace Orux.Application.WorkflowQueries;

internal sealed record FilesQuery()
    : IQuery<List<WorkflowFileReference>>;

internal sealed class FilesHandler(
    WorkflowTables workflowTables,
    LedgerStorage writer)
    : IQueryHandler<FilesQuery, List<WorkflowFileReference>>
{
    /// <inheritdoc />
    public Result<List<WorkflowFileReference>> Handle(
        FilesQuery message,
        CancellationToken cancellation)
    {
        lock (writer.Sync)
            return Result<List<WorkflowFileReference>>.Success(
                workflowTables.WorkflowFiles.Files());
    }
}
