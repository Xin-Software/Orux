using static Orux.Application.Ledger.LedgerRunLifecycle;
using Orux.Core;

namespace Orux.Application.RunCommands;

internal sealed record ClaimCommand(bool Foreground, bool? Discovery)
    : ICommand<(Run, string)?>;

internal sealed class ClaimHandler(
    ExecutionTables executionTables,
    UsageTables usageTables,
    LedgerAccounting accounting,
    BudgetPolicy Budget,
    LedgerToolOperations Tools,
    Catalog Catalog,
    LedgerRunLifecycle ledger)
    : ICommandHandler<ClaimCommand, (Run, string)?>
{
    /// <inheritdoc />
    public Result<(Run, string)?> Handle(ClaimCommand message, CancellationToken cancellation)
    {
        ledger.ExpireExecutions();
        (Run Run, string Prompt) next = executionTables.Runs.Claim(
                            message.Foreground,
                            message.Discovery,
                            usageTables.OperatingHolds.ReadClaim() == null
            || accounting.OpenForNewWork())
            .Select(r => (Run: ReadRun(r), Prompt: r.Prompt)).SingleOrDefault();
        if (next.Run == null || !Budget.ReleaseExecution(next.Run))
            return Result<(Run, string)?>.Success(null);
        Tools.Acquire(next.Run.RunId);
        if (
            next.Run.State == "queued"
            || next.Run.State == "resuming"
            && (
                Catalog.DesignFor(next.Run.WorkflowVersion) != null
                || executionTables.Invocations.ReadClaim(next.Run.RunId) != null))
        {
            ledger.Change(next.Run.RunId, "running");
            next.Run = next.Run with { State = "running" };
        }
        executionTables.Dispatching.InsertClaim(next.Run.RunId);
        return Result<(Run, string)?>.Success(next);
    }
}
