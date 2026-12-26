using Orux.Core;

namespace Orux.Application.WorkflowQueries;

internal sealed record DraftQuery(string Id)
    : IQuery<WorkflowDraft?>;

internal sealed class DraftHandler(
    WorkflowStore workflowStore,
    LedgerStorage writer)
    : IQueryHandler<DraftQuery, WorkflowDraft?>
{
    /// <inheritdoc />
    public Result<WorkflowDraft?> Handle(DraftQuery message, CancellationToken cancellation)
    {
        string id = message.Id;
        lock (writer.Sync)
            return Result<WorkflowDraft?>.Success(workflowStore.Draft(id));
    }
}
