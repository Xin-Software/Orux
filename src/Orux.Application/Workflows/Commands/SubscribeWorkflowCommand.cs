namespace Orux.Application.Workflows.Commands;

/// <summary>Requests the subscribe workflow operation.</summary>
public sealed record SubscribeWorkflowCommand(
    string Run,
    string? Thread)
    : ICommand<object>;

internal sealed class SubscribeWorkflowHandler(
    IRunReader runs,
    IBrainStore brainStore,
    IInvocationReader invocationData,
    IWorkflowStateStore workflowData,
    WorkflowSubscriptions workflowSubscriptions)
    : ISyncCommandHandler<SubscribeWorkflowCommand, object>
{
    /// <inheritdoc />
    public Result<object> Handle(SubscribeWorkflowCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        string? thread = message.Thread;
        brainStore.RequireBrain();
        runs.RequireRun("local", run);
        if (!invocationData.IsIndependentInvocation(run))
            throw new ApiError(422, "not_delegated");
        if (thread != null)
            workflowData.SubscribeWorkflow(run, thread);
        workflowSubscriptions.NotifySubscribers(run);
        return Result<object>.Success(new { runId = run, conversationId = thread });
    }
}
