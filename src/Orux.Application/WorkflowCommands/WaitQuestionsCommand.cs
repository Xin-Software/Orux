namespace Orux.Application.WorkflowCommands;

internal sealed record WaitQuestionsCommand(
    Run Run,
    IEnumerable<string> Visits,
    bool Quiescent)
    : ICommand<int>;

internal sealed class WaitQuestionsHandler(
    IExecutionStore executionStore,
    IExecutionChanges changes,
    LedgerBlockState ledger)
    : ISyncCommandHandler<WaitQuestionsCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(WaitQuestionsCommand message, CancellationToken cancellation)
    {
        Run run = message.Run;
        IEnumerable<string> visits = message.Visits;
        if (ledger.Runs.IsCancelling(run.RunId))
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
        ledger.Calls.ArmCalls(run.RunId, visits);
        foreach (string v in visits)
            if (
                executionStore.PublishQuestion(v, run.RunId)
            )
                changes.DescendantProjectionChanged(run.RunId);
        ledger.Runs.Change(
            run.RunId,
            ledger.ResolvedVisit(run.RunId, visits) == null ? "suspended" : "resuming");
        return Result<int>.Success(0);
    }
}
