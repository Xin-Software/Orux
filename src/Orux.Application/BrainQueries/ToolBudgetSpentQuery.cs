using Orux.Core;

namespace Orux.Application.BrainQueries;

internal sealed record ToolBudgetSpentQuery(string Run)
    : IQuery<bool>;

internal sealed class ToolBudgetSpentHandler(
    ILedgerReader ledgerReader,
    WorkflowCalls Calls,
    ExecutionLimits Limits)
    : ISyncQueryHandler<ToolBudgetSpentQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(ToolBudgetSpentQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        lock (ledgerReader.Sync)
            return Result<bool>.Success(Calls.FindInitiator(
                run) != null && Calls.TreeToolAdmissions(run) >= Limits.Tools);
    }
}
