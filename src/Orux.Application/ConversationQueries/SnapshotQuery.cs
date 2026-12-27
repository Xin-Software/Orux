using Orux.Core;

namespace Orux.Application.ConversationQueries;

internal sealed record SnapshotQuery(string Run)
    : IQuery<Evidence>;

internal sealed class SnapshotHandler(
    IDispatchReader dispatchReader,
    IExecutionReader executionReader,
    ILedgerReader ledgerReader,
    LedgerAccounting accounting,
    ExecutionLimits Limits,
    LedgerExecutionRecords ledger)
    : IQueryHandler<SnapshotQuery, Evidence>
{
    /// <inheritdoc />
    public Result<Evidence> Handle(SnapshotQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        lock (ledgerReader.Sync)
        {
            Usage usage = accounting.UsageForRun(run, true);
            Usage rootUsage = ledger.Calls.IsChild(run)
                ? accounting.UsageForRun(ledgerReader.BudgetRoot(run), true)
                : usage;
            long revision = Convert.ToInt64(
                executionReader.GetRecordRevisionById(run));
            long failures = Convert.ToInt64(
                dispatchReader.ReadSnapshot(run));
            string? state = executionReader.GetStateById(run) as string;
            return Result<Evidence>.Success(new(
                revision,
                state != "completed",
                usage,
                Math.Max(0, Limits.Calls - rootUsage.Calls),
                failures));
        }
    }
}
