namespace Orux.Application.WorkflowCommands;

internal sealed record WaitQuestionsCommand(
    Run Run,
    IEnumerable<string> Visits,
    bool Quiescent)
    : ICommand<int>;

internal sealed class WaitQuestionsHandler(
    WorkflowCalls calls,
    ExecutionLifecycle lifecycle,
    IExecutionStore executionStore,
    IExecutionChanges changes,
    VisitResolutionReader reader)
    : ISyncCommandHandler<WaitQuestionsCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(WaitQuestionsCommand message, CancellationToken cancellation)
    {
        Run run = message.Run;
        IEnumerable<string> visits = message.Visits;
        if (executionStore.GetStateById(run.RunId) == "cancelling")
            return Result<int>.Success(0);
        // A native completion may commit after this dispatcher's state read.
        // Preserve its durable wakeup; the next dispatch reconciles the fresh checkpoint.
        if (run.State == "running"
            && executionStore.GetStateById(run.RunId) is string current && current ==
                "resuming")
            return Result<int>.Success(0);
        if (message.Quiescent)
            executionStore.MarkQuiet(run.RunId);
        else
            executionStore.ClearQuiet(run.RunId);
        calls.ArmCalls(run.RunId, visits);
        foreach (string v in visits)
            if (
                executionStore.PublishQuestion(v, run.RunId)
            )
                changes.DescendantProjectionChanged(run.RunId);
        lifecycle.Change(
            run.RunId,
            reader.Read(new(run.RunId, visits)) == null ? "suspended" : "resuming");
        return Result<int>.Success(0);
    }
}
