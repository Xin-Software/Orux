using Orux.Core;

namespace Orux.Application.WorkflowCommands;

/// <summary>Requests the subscribe workflow operation.</summary>
public sealed record SubscribeWorkflowCommand(
    string Run,
    string? Thread)
    : ICommand<object>;

internal sealed class SubscribeWorkflowHandler(
    IRunReader runs,
    IBrainStore brainStore,
    IExecutionStore executionStore,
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
        if (!executionStore.IsIndependentInvocation(run))
            throw new ApiError(422, "not_delegated");
        if (thread != null)
            executionStore.SubscribeWorkflow(run, thread);
        workflowSubscriptions.NotifySubscribers(run);
        return Result<object>.Success(new { runId = run, conversationId = thread });
    }
}
