using Orux.Core;

namespace Orux.Application.WorkflowCommands;

internal sealed record CancelVisitCommand(string Run, string Visit)
    : ICommand<int>;

internal sealed class CancelVisitHandler(
    ExecutionTables executionTables,
    LedgerStorage writer,
    ActiveRunRegistry Active,
    LedgerBlockState ledger)
    : ICommandHandler<CancelVisitCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(CancelVisitCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        string visit = message.Visit;
        if (executionTables.BlockQuestions.UpdateCancelVisit(run, visit) > 0)
            writer.DescendantProjectionChanged(run);
        foreach ((string Id, string State) child in executionTables.Invocations.CancelVisit(
            run,
            visit)
            .Select(r => (Id: r.Child, State: r.State)).ToList())
        {
            ledger.Runs.CloseInteraction(child.Id, "cancelled");
            ledger.Runs.Change(child.Id, child.State == "queued" ? "cancelled" : "cancelling");
            writer.AfterCommit(() => Active.Signal(child.Id));
        }
        // The cancelled parent activity must not consume a late result. Descendant settlement
        // remains independently tracked by HasUnsettledChildren, including uncertain effects.
        executionTables.Invocations.UpdateCancelVisit(run, visit);
        return Result<int>.Success(0);
    }
}
