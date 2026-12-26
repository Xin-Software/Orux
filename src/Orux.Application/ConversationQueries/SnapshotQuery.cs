using Orux.Core;

namespace Orux.Application.ConversationQueries;

internal sealed record SnapshotQuery(string Run)
    : IQuery<Evidence>;

internal sealed class SnapshotHandler(
    DispatchTables dispatchTables,
    ExecutionTables executionTables,
    LedgerStorage writer,
    LedgerAccounting accounting,
    ExecutionLimits Limits,
    LedgerExecutionRecords ledger)
    : IQueryHandler<SnapshotQuery, Evidence>
{
    /// <inheritdoc />
    public Result<Evidence> Handle(SnapshotQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        lock (writer.Sync)
        {
            Usage usage = accounting.UsageForRun(run, true);
            Usage rootUsage = ledger.Calls.IsChild(run)
                ? accounting.UsageForRun(writer.BudgetRoot(run), true)
                : usage;
            long revision = Convert.ToInt64(
                executionTables.Runs.GetRecordRevisionById(run));
            long failures = Convert.ToInt64(
                dispatchTables.LocalCalls.ReadSnapshot(run));
            string? state = executionTables.Runs.GetStateById(run) as string;
            return Result<Evidence>.Success(new(
                revision,
                state != "completed",
                usage,
                Math.Max(0, Limits.Calls - rootUsage.Calls),
                failures));
        }
    }
}
