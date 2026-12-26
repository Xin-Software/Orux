using Orux.Core;

namespace Orux.Application.BrainQueries;

internal sealed record ToolBudgetSpentQuery(string Run)
    : IQuery<bool>;

internal sealed class ToolBudgetSpentHandler(
    LedgerStorage writer,
    WorkflowCalls Calls,
    ExecutionLimits Limits)
    : IQueryHandler<ToolBudgetSpentQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(ToolBudgetSpentQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        lock (writer.Sync)
            return Result<bool>.Success(Calls.FindInitiator(
                run) != null && Calls.TreeToolAdmissions(run) >= Limits.Tools);
    }
}
