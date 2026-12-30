namespace Orux.Application.Workflows.Commands;

internal sealed record WaitQuestionsCommand(
    Run Run,
    IEnumerable<string> Visits,
    bool Quiescent)
    : ICommand<int>;

internal sealed class WaitQuestionsHandler(
    IInvocationStore invocations,
    ExecutionLifecycle lifecycle,
    IRunMetadataStore metadata,
    IInteractionStore questions,
    IExecutionChanges changes,
    VisitResolutionReader reader)
    : ISyncCommandHandler<WaitQuestionsCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(WaitQuestionsCommand message, CancellationToken cancellation)
    {
        Run run = message.Run;
        IEnumerable<string> visits = message.Visits;
        if (metadata.GetStateById(run.RunId) == "cancelling")
            return Result<int>.Success(0);
        // A native completion may commit after this dispatcher's state read.
        // Preserve its durable wakeup; the next dispatch reconciles the fresh checkpoint.
        if (run.State == "running"
            && metadata.GetStateById(run.RunId) is string current && current ==
                "resuming")
            return Result<int>.Success(0);
        if (message.Quiescent)
            metadata.MarkQuiet(run.RunId);
        else
            metadata.ClearQuiet(run.RunId);
        foreach (string visit in visits)
            invocations.ArmCalls(run.RunId, visit);
        foreach (string v in visits)
            if (
                questions.PublishQuestion(v, run.RunId)
            )
                changes.DescendantProjectionChanged(run.RunId);
        lifecycle.Change(
            run.RunId,
            reader.Read(new(run.RunId, visits)) == null ? "suspended" : "resuming");
        return Result<int>.Success(0);
    }
}
