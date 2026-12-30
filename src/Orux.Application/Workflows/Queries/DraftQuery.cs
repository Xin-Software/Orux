namespace Orux.Application.Workflows.Queries;

/// <summary>Gets the current editable workflow draft.</summary>
public sealed record DraftQuery(string Id)
    : IQuery<WorkflowDraft?>;

internal sealed class DraftHandler(
    IWorkflowReader reader)
    : ISyncQueryHandler<DraftQuery, WorkflowDraft?>
{
    /// <inheritdoc />
    public Result<WorkflowDraft?> Handle(DraftQuery message, CancellationToken cancellation)
    {
        string id = message.Id;
        return Result<WorkflowDraft?>.Success(reader.Draft(id));
    }
}
