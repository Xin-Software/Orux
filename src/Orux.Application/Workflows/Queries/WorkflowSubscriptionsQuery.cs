namespace Orux.Application.Workflows.Queries;

/// <summary>Requests workflow subscriptions data.</summary>
public sealed record WorkflowSubscriptionsQuery(string Thread)
    : IQuery<object>;

internal sealed class WorkflowSubscriptionsHandler(
    IWorkflowStateReader workflowData)
    : ISyncQueryHandler<WorkflowSubscriptionsQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(WorkflowSubscriptionsQuery message, CancellationToken cancellation)
    {
        string thread = message.Thread;
        return Result<object>.Success(
            workflowData.WorkflowSubscriptions(thread)
            .Select(r => new
            {
                runId = r.Id,
                state = r.State,
                parent = r.Parent,
                sessionId = r.Session,
                version = r.Version
            }).ToList());
    }
}
