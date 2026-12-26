namespace Orux.Application.RunQueries;

internal sealed record OperationUncertainQuery(string Run, string Visit)
    : IQuery<bool>;

internal sealed class OperationUncertainHandler(
    DispatchTables dispatchTables,
    ExecutionTables executionTables,
    UsageTables usageTables,
    LedgerStorage writer,
    ExecutionRecovery ledger)
    : IQueryHandler<OperationUncertainQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(OperationUncertainQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        string visit = message.Visit;
        lock (writer.Sync)
        {
            if (ledger.PendingDelegation(run))
                return Result<bool>.Success(true);
            return Result<bool>.Success(dispatchTables.LocalIntents.ReadOperationUncertain(run)
                    != null ||
                dispatchTables.LocalCalls.ReadOperationUncertain(run, visit) != null ||
                usageTables.Attempts.ReadOperationUncertain(run, visit) != null ||
                executionTables.Invocations.ReadHasUnsettledChildren(run, visit) != null);
        }
    }
}
