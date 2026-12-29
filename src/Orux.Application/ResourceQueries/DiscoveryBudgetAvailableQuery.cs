namespace Orux.Application.ResourceQueries;

internal sealed record DiscoveryBudgetAvailableQuery(int Limit)
    : IQuery<bool>;

internal sealed class DiscoveryBudgetAvailableHandler(
    DiscoveryBudgetAvailableReader reader) : ISyncQueryHandler<DiscoveryBudgetAvailableQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(
        DiscoveryBudgetAvailableQuery query,
        CancellationToken cancellation) =>
        Result<bool>.Success(reader.Read(query));
}

internal sealed class DiscoveryBudgetAvailableReader(
    IAccountingProjection accounting)
{
    internal bool Read(DiscoveryBudgetAvailableQuery message)
    {
        int limit = message.Limit;
        return limit < 0 || accounting.RecentDiscoveryRequests() < limit;
    }
}
