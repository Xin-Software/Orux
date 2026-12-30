namespace Orux.Application.Runs.Queries;

internal sealed record OperationUncertainQuery(string Run, string Visit)
    : IQuery<bool>;

internal sealed class OperationUncertainHandler(
    IDispatchReader dispatchReader,
    IInvocationReader invocationData,
    IUsageReader usageReader,
    ExecutionRecovery ledger)
    : ISyncQueryHandler<OperationUncertainQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(OperationUncertainQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        string visit = message.Visit;
        if (ledger.PendingDelegation(run))
            return Result<bool>.Success(true);
        return Result<bool>.Success(dispatchReader.HasUncertainIntent(run) ||
            dispatchReader.HasUncertainCall(run, visit) ||
            usageReader.IsOperationUncertain(run, visit) ||
            invocationData.HasUnsettledChildren(run, visit));
    }
}

/// <summary>Dispatches OperationUncertain requests.</summary>
public static class OperationUncertainQueryExtensions
{
    /// <summary>Reads the OperationUncertain projection.</summary>
    public static bool OperationUncertain(this IQueryBus queries, string run, string visit) =>
        queries.Get<OperationUncertainQuery, bool>(new(run, visit)).Require();
}
