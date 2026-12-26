namespace Orux.Application.WorkflowQueries;

internal sealed record WorkflowSubscriptionsQuery(string Thread)
    : IQuery<object>;

internal sealed class WorkflowSubscriptionsHandler(
    ExecutionTables executionTables,
    LedgerStorage writer)
    : IQueryHandler<WorkflowSubscriptionsQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(WorkflowSubscriptionsQuery message, CancellationToken cancellation)
    {
        string thread = message.Thread;
        lock (writer.Sync)
            return Result<object>.Success(
                executionTables.WorkflowSubscriptions.WorkflowSubscriptions(thread)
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
