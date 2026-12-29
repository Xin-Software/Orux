using Orux.Core;

namespace Orux.Application.WorkflowCommands;

internal sealed record CancelVisitCommand(string Run, string Visit)
    : ICommand<int>;

internal sealed class CancelVisitHandler(
    IExecutionStore executionStore,
    ICommitActions commit,
    IExecutionChanges changes,
    ActiveRunRegistry Active,
    LedgerBlockState ledger)
    : ISyncCommandHandler<CancelVisitCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(CancelVisitCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        string visit = message.Visit;
        if (executionStore.CancelQuestions(run, visit))
            changes.DescendantProjectionChanged(run);
        foreach ((string Id, string State) child in executionStore.CancelVisit(
            run,
            visit)
            .Select(r => (Id: r.Child, State: r.State)).ToList())
        {
            ledger.Runs.CloseInteraction(child.Id, "cancelled");
            ledger.Runs.Change(child.Id, Domain.Runs.Run.CancellationState(child.State));
            commit.AfterCommit(() => Active.Signal(child.Id));
        }
        // The cancelled parent activity must not consume a late result. Descendant settlement
        // remains independently tracked by HasUnsettledChildren, including uncertain effects.
        executionStore.CancelInvocations(run, visit);
        return Result<int>.Success(0);
    }
}
