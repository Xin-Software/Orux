using Orux.Core;

namespace Orux.Application.WorkflowCommands;

/// <summary>Requests the subscribe workflow operation.</summary>
public sealed record SubscribeWorkflowCommand(
    string Run,
    string? Thread)
    : ICommand<object>;

internal sealed class SubscribeWorkflowHandler(
    BrainStore brainStore,
    ExecutionTables executionTables,
    WorkflowCalls ledger)
    : ICommandHandler<SubscribeWorkflowCommand, object>
{
    /// <inheritdoc />
    public Result<object> Handle(SubscribeWorkflowCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        string? thread = message.Thread;
        brainStore.RequireBrain();
        ledger.Runs.Get("local", run);
        if (executionTables.Invocations.ReadSubscribeWorkflow(run) == null)
            throw new ApiError(422, "not_delegated");
        if (thread != null)
            executionTables.WorkflowSubscriptions.InsertSubscribeWorkflow(run, thread);
        ledger.NotifySubscribers(run);
        return Result<object>.Success(new { runId = run, conversationId = thread });
    }
}
