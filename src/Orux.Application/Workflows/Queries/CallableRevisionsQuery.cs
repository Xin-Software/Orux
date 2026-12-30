namespace Orux.Application.Workflows.Queries;

/// <summary>Requests callable revisions.</summary>
public sealed record CallableRevisionsQuery()
    : IQuery<List<string>>;

internal sealed class CallableRevisionsHandler(
    IWorkflowReader workflowReader)
    : ISyncQueryHandler<CallableRevisionsQuery, List<string>>
{
    /// <inheritdoc />
    public Result<List<string>> Handle(
        CallableRevisionsQuery message,
        CancellationToken cancellation)
    {
        return Result<List<string>>.Success(
            workflowReader.CallableRevisions());
    }
}
