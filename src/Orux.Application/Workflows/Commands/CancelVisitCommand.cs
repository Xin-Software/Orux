namespace Orux.Application.Workflows.Commands;

internal sealed record CancelVisitCommand(string Run, string Visit)
    : ICommand<int>;

internal sealed class CancelVisitHandler(
    ExecutionLifecycle lifecycle,
    IInteractionStore questions,
    IInvocationStore invocationData,
    ICommitActions commit,
    IExecutionChanges changes,
    ActiveRunRegistry Active)
    : ISyncCommandHandler<CancelVisitCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(CancelVisitCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        string visit = message.Visit;
        if (questions.CancelQuestions(run, visit))
            changes.DescendantProjectionChanged(run);
        foreach ((string Id, string State) child in invocationData.CancelVisit(
            run,
            visit)
            .Select(r => (Id: r.Child, State: r.State)).ToList())
        {
            lifecycle.CloseInteraction(child.Id, "cancelled");
            lifecycle.Change(child.Id, Domain.Runs.Run.CancellationState(child.State));
            commit.AfterCommit(() => Active.Signal(child.Id));
        }
        // The cancelled parent activity must not consume a late result. Descendant settlement
        // remains independently tracked by HasUnsettledChildren, including uncertain effects.
        invocationData.CancelInvocations(run, visit);
        return Result<int>.Success(0);
    }
}
