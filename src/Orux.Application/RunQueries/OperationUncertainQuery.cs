namespace Orux.Application.RunQueries;

internal sealed record OperationUncertainQuery(string Run, string Visit)
    : IQuery<bool>;

internal sealed class OperationUncertainHandler(
    IDispatchReader dispatchReader,
    IExecutionReader executionReader,
    IUsageReader usageReader,
    ILedgerReader ledgerReader,
    ExecutionRecovery ledger)
    : IQueryHandler<OperationUncertainQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(OperationUncertainQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        string visit = message.Visit;
        lock (ledgerReader.Sync)
        {
            if (ledger.PendingDelegation(run))
                return Result<bool>.Success(true);
            return Result<bool>.Success(dispatchReader.HasUncertainIntent(run)
                    != null ||
                dispatchReader.HasUncertainCall(run, visit) != null ||
                usageReader.ReadOperationUncertain(run, visit) != null ||
                executionReader.ReadHasUnsettledChildren(run, visit) != null);
        }
    }
}
